using Microsoft.AspNetCore.Mvc.ModelBinding;
using NodaTime;
using NodaTime.Text;

namespace Nullref.Timesheets.WebsiteApi.Binding;

/// <summary>Binds <see cref="LocalDate"/> and <see cref="LocalDateTime"/> from route and query values (ISO 8601), so filters can use NodaTime types (standards.md §18).</summary>
public class NodaTimeModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var type = Nullable.GetUnderlyingType(context.Metadata.ModelType) ?? context.Metadata.ModelType;

        if (type == typeof(LocalDate))
            return new NodaTimeBinder<LocalDate>(LocalDatePattern.Iso);
        if (type == typeof(LocalDateTime))
            return new NodaTimeBinder<LocalDateTime>(LocalDateTimePattern.GeneralIso);

        return null;
    }

    private sealed class NodaTimeBinder<T> : IModelBinder
        where T : struct
    {
        private readonly IPattern<T> _pattern;

        public NodaTimeBinder(IPattern<T> pattern)
        {
            _pattern = pattern;
        }

        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
            if (result == ValueProviderResult.None)
                return Task.CompletedTask;

            bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
            var text = result.FirstValue;

            if (string.IsNullOrWhiteSpace(text))
                return Task.CompletedTask;

            var parsed = _pattern.Parse(text);
            if (parsed.Success)
                bindingContext.Result = ModelBindingResult.Success(parsed.Value);
            else
                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, $"'{text}' is not a valid ISO 8601 value.");

            return Task.CompletedTask;
        }
    }
}
