using GenPower.Client.Models.Entities;
namespace GenPower.Client.ViewModels;
public sealed record PaymentReceiptViewModel(PaymentAttempt Payment, InvoiceCopy Invoice);
