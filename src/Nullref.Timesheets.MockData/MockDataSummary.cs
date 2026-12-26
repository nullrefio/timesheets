namespace Nullref.Timesheets.MockData;

public sealed class MockDataSummary
{
    public int Facilities { get; set; }
    public int TimeZones { get; set; }
    public int Clinicians { get; set; }
    public int Assignments { get; set; }
    public int W2Assignments { get; set; }
    public int Contractor1099Assignments { get; set; }
    public int Timesheets { get; set; }
    public int ShiftEntries { get; set; }
    public int Expenses { get; set; }
    public int ClockPunches { get; set; }
    public int TimesheetScans { get; set; }
    public int Credentials { get; set; }
    public int BackupApprovers { get; set; }
    public int Delegations { get; set; }
    public Dictionary<TimesheetStatusConstants, int> TimesheetsByStatus { get; set; } = [];
    public Dictionary<InvoiceStatusConstants, int> InvoicesByStatus { get; set; } = [];
    public int PayrollBatches { get; set; }
    public int CorrectionsRequested { get; set; }
    public decimal InvoicedTotal { get; set; }
    public decimal PayrollTotal { get; set; }
    public string Password { get; set; } = string.Empty;
    public List<string> Accounts { get; set; } = [];

    public override string ToString()
    {
        var lines = new List<string>
        {
            $"Facilities {Facilities} in {TimeZones} time zones; clinicians {Clinicians}; assignments {Assignments} ({W2Assignments} W-2, {Contractor1099Assignments} 1099)",
            $"Timesheets {Timesheets}: " + string.Join(", ", TimesheetsByStatus.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")),
            $"Shift entries {ShiftEntries}; expenses {Expenses}; clock punches {ClockPunches}; paper timesheet scans {TimesheetScans}; credentials {Credentials}; backup approvers {BackupApprovers}; delegations {Delegations}; corrections requested {CorrectionsRequested}",
            $"Invoices: " + string.Join(", ", InvoicesByStatus.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")) + $" (issued/paid total {InvoicedTotal:N2})",
            $"Payroll batches {PayrollBatches} (total {PayrollTotal:N2})",
            $"Every account uses the password '{Password}'. Sign in as one of: " + string.Join(", ", Accounts),
        };
        return string.Join(Environment.NewLine, lines);
    }
}
