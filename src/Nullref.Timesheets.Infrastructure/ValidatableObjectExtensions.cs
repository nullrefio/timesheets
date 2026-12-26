using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Common.ModelBases.Models;

namespace Nullref.Timesheets.Infrastructure;

public static class ValidatableObjectExtensions
{
    public const int MaxPageSize = 100;

    [return: NotNullIfNotNull(nameof(item))]
    public static string? ValidateString(this string? item)
    {
        return item?.HtmlSanitize();
    }

    public static T Validate<T>(this T? item)
        where T : IValidatableObject
    {
        if (item is null) throw new ArgumentNullException(nameof(item));

        var validationResults = new List<ValidationResult>();

        // must pass validateAllProperties:true, otherwise only [Required] attribute is validated
        var processedList = new List<object>();
        var isValid = Validate(item, validationResults, processedList);

        // The shared paging base class sets no upper bound, so every paged query is capped here.
        if (item is PagingCriteriaModel { PageSize: > MaxPageSize })
        {
            validationResults.Add(new ValidationResult($"The page size can be {MaxPageSize} at most.", [nameof(PagingCriteriaModel.PageSize)]));
            isValid = false;
        }

        if (!isValid)
        {
            // project the validation results to the structure expected by the exception and ultimately the API result
            throw new RequestValidationException(validationResults
                .Select(x => new
                {
                    Path = string.Join(".", x.MemberNames),
                    x.ErrorMessage
                })
                .GroupBy(x => x.Path)
                .ToDictionary(
                    x => x.Key,
                    x => x
                        .Select(y => new FieldErrorModel
                        {
                            Message = y.ErrorMessage ?? string.Empty
                        })));
        }
        return item;
    }

    public static ListItemsModel<T> Validate<T>(this ListItemsModel<T> list)
        where T : class, IValidatableObject, IModel
    {
        list.Items.ForEach(x => x.Validate());
        return list;
    }

    private static readonly ConcurrentDictionary<System.Type, PropertyInfo[]> _propertyCache = new();
    private static readonly ConcurrentDictionary<System.Type, PropertyInfo[]> _propertyAutoTrimCache = new();
    private static readonly ConcurrentDictionary<System.Type, PropertyInfo[]> _propertyAutoRequiredCache = new();

    private static bool Validate(IValidatableObject item, List<ValidationResult> validationResults, List<object> processedList)
    {
        processedList.Add(item);
        var context = new ValidationContext(item);
        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(item, context, results, validateAllProperties: true);
        validationResults.AddRange(results);

        var propertiesAll = _propertyCache.GetOrAdd(item.GetType(), t => t.GetProperties());
        var propertiesAutoTrim = _propertyAutoTrimCache.GetOrAdd(item.GetType(), t => propertiesAll.Where(p => p.CustomAttributes.Any(a => a.AttributeType == typeof(AutoTrimAttribute))).ToArray());
        var propertiesAutoRequired = _propertyAutoRequiredCache.GetOrAdd(item.GetType(), t => propertiesAll.Where(p => p.CustomAttributes.Any(a => a.AttributeType == typeof(RequiredAttribute))).ToArray());

        //For all string properties marked with 'AutoTrim' ensure that they are trimmed
        //Do this before checking for the [Required] attribute as by default it
        //does not allow empty strings, so if the Trim creates an empty string, it is a validation error
        foreach (var prop in propertiesAutoTrim)
        {
            var v = prop.GetValue(item);
            if (v is string and not null)
            {
                var v1 = (string)v;
                var v2 = v1.Trim();
                if (v1 != v2)
                    prop.SetValue(item, v2);
            }
        }

        //Walk down the hierarchy
        foreach (var prop in propertiesAll)
        {
            var v = prop.GetValue(item);
            if (v != null)
            {
                var t = v.GetType();
                //If a validatable object then walk down its tree to validate
                if (v is IValidatableObject v1 && !processedList.Contains(v1))
                {
                    isValid &= Validate(v1, validationResults, processedList);
                }
                //If List<T> and T is IValidatableObject then loop through the list
                else if (t.IsGenericType &&
                    t.GetGenericTypeDefinition().IsAssignableFrom(typeof(List<>)) &&
                    t.GenericTypeArguments.Length == 1 &&
                    t.GenericTypeArguments[0].IsAssignableTo(typeof(IValidatableObject)))
                {
                    if (v is System.Collections.IEnumerable v2)
                    {
                        foreach (IValidatableObject child in v2)
                        {
                            isValid &= Validate(child, validationResults, processedList);
                        }
                    }
                }
            }
        }

        //Check the [Required] attribute
        foreach (var prop in propertiesAutoRequired)
        {
            // Validate required dates (non-nullable and value = 1/1/1)
            // The required attribute alone does not handle this as it defaults to 1/1/1 if the property is completely missing
            if (prop.PropertyType == typeof(DateTime) && (DateTime)prop.GetValue(item)! == default)
            {
                validationResults.Add(new ValidationResult($"The {prop.Name} field is required.", new[] { prop.Name }));
                isValid = false;
            }

            if (prop.PropertyType == typeof(LocalDate) && (LocalDate)prop.GetValue(item)! == default)
            {
                validationResults.Add(new ValidationResult($"The {prop.Name} field is required.", new[] { prop.Name }));
                isValid = false;
            }
        }

        //Verify all GUIDs are set to real values, not the empty GUID
        var propertiesGuid = propertiesAll.Where(p => p.PropertyType == typeof(Guid) || p.PropertyType == typeof(Guid?)).ToList();
        foreach (var prop in propertiesGuid)
        {
            var v = prop.GetValue(item);
            if (v is Guid v2 && v2 == Guid.Empty)
            {
                validationResults.Add(new ValidationResult($"The {prop.Name} field cannot be empty.", new[] { prop.Name }));
                isValid = false;
            }
        }

        return isValid;
    }
}
