namespace GenPower.Client.Models.Entities;

public partial class CardCheckout
{
    public string Id { get; set; } = null!;
    public string InvoiceId { get; set; } = null!;
    public string CustomerId { get; set; } = null!;
    public decimal Amount
    {
        get; set;
    }
    public string Currency { get; set; } = null!;
    public string Status { get; set; } = "Creating";
    public string? ActiveInvoiceId
    {
        get; set;
    }
    public string? ProviderSessionId
    {
        get; set;
    }
    public string? CheckoutUrl
    {
        get; set;
    }
    public DateTime CreatedAt
    {
        get; set;
    }
}
