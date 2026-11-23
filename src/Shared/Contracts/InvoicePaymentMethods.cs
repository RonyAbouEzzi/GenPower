namespace GenPower.Contracts;

public static class InvoicePaymentMethods
{
    public const string Cash = "Cash";
    public const string Online = "Online";
    private const string CashReferencePrefix = "cash-";

    public static string CashReference(string paymentId) => CashReferencePrefix + paymentId;

    public static string FromReference(string reference) =>
        reference.StartsWith(CashReferencePrefix, StringComparison.Ordinal) ? Cash : Online;
}
