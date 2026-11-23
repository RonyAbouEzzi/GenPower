using Microsoft.AspNetCore.Mvc.Filters;
namespace DieselManagement.Web.Infrastructure;
public sealed class BusinessExceptionFilter(ILogger<BusinessExceptionFilter> logger):IExceptionFilter
{
    public void OnException(ExceptionContext c){if(c.Exception is DbUpdateConcurrencyException or DbUpdateException){logger.LogWarning(c.Exception,"Supplier change rejected at {Path}",c.HttpContext.Request.Path);c.Result=new ViewResult{ViewName="~/Views/Shared/Problem.cshtml",ViewData=new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),c.ModelState){{"Title","Changes could not be saved"},{"Message",c.Exception is DbUpdateConcurrencyException?"This record changed while you were working. Return to the page, refresh it and try again.":"The change conflicts with an existing record or a business constraint. Return to the form and check the values."}}};c.ExceptionHandled=true;c.HttpContext.Response.StatusCode=409;}else if(c.Exception is RuleException e){c.Result=new BadRequestObjectResult(new{error=e.Message});c.ExceptionHandled=true;}}
}
