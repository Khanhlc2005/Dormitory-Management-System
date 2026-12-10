namespace Dorm.Infrastructure.Modules.Billing.Entities;

public enum UtilityType { Electricity, Water }

/// <summary>Nguon cua chi so: nhap tay hoac import XML.</summary>
public enum ReadingSource { Manual, XmlImport }

/// <summary>Khong co Overdue: tinh tu DueDate va so con no (BR-32).</summary>
public enum InvoiceStatus { Unpaid, PartiallyPaid, Paid, Cancelled }

public enum InvoiceLineType { Rent, Electricity, Water }

public enum PaymentMethod { Cash, BankTransfer }
