namespace DieselManagement.Web.Models;

public sealed record AssistantPage(bool IsConfigured, string Model, string? Question = null,
    string? Error = null, AssistantAnswer? Answer = null)
{
    public const int MaxQuestionLength = 300;
}

public sealed record AssistantAnswer(string Summary, string? SourceLabel = null, string? SourceUrl = null,
    IReadOnlyList<AssistantRecord>? Records = null, string? Note = null, string? GeneratedBy = null);

public sealed record AssistantRecord(string OrderNumber, string Status, decimal Litres, string? DetailsUrl);
