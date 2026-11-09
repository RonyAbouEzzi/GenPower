using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace GenPower.Client.Infrastructure;

/// <summary>Renders a decorative icon from the layout's local SVG symbol set.</summary>
[HtmlTargetElement("gp-icon")]
public sealed class IconTagHelper : TagHelper
{
    public string Name { get; set; } = "bolt";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "icon");
        output.Attributes.SetAttribute("aria-hidden", "true");
        var symbol = new TagBuilder("use");
        symbol.Attributes["href"] = "#i-" + Name;
        output.Content.SetHtmlContent(symbol);
    }
}
