using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ECommerce.Admin.TagHelpers;

/// <summary>
/// Renders a complete horizontal form row for a model property: label, the right input for the
/// property type, the hint from <c>[Display(Description = ...)]</c> and the validation message.
/// </summary>
/// <example>
/// <code>
/// &lt;admin-field asp-for="Price" addon="USD" /&gt;
/// &lt;admin-field asp-for="CategoryId" asp-items="Model.AvailableCategories" option-label="Select a category" /&gt;
/// &lt;admin-field asp-for="ShortDescription" rows="3" /&gt;
/// </code>
/// </example>
[HtmlTargetElement("admin-field", Attributes = ForAttributeName, TagStructure = TagStructure.WithoutEndTag)]
public sealed class AdminFieldTagHelper : TagHelper
{
    private const string ForAttributeName = "asp-for";

    private readonly IHtmlGenerator _generator;

    public AdminFieldTagHelper(IHtmlGenerator generator)
    {
        _generator = generator;
    }

    [HtmlAttributeName(ForAttributeName)]
    public ModelExpression For { get; set; } = default!;

    [HtmlAttributeName("asp-items")]
    public IEnumerable<SelectListItem>? Items { get; set; }

    [HtmlAttributeName("option-label")]
    public string? OptionLabel { get; set; }

    /// <summary>
    /// Overrides the input type, e.g. "email", "url" or "password".
    /// </summary>
    [HtmlAttributeName("type")]
    public string? InputType { get; set; }

    /// <summary>
    /// Renders a textarea with this many rows.
    /// </summary>
    [HtmlAttributeName("rows")]
    public int Rows { get; set; }

    [HtmlAttributeName("label")]
    public string? Label { get; set; }

    [HtmlAttributeName("hint")]
    public string? Hint { get; set; }

    /// <summary>
    /// Text shown after the input, such as a currency or a unit.
    /// </summary>
    [HtmlAttributeName("addon")]
    public string? Addon { get; set; }

    [HtmlAttributeName("readonly")]
    public bool ReadOnly { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var modelType = Nullable.GetUnderlyingType(For.Metadata.ModelType) ?? For.Metadata.ModelType;
        var hint = Hint ?? For.Metadata.Description;

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "row mb-3 admin-field");

        var content = new HtmlContentBuilder();

        if (modelType == typeof(bool))
        {
            content.AppendHtml("<div class=\"col-md-9 offset-md-3\"><div class=\"form-check form-switch\">");
            content.AppendHtml(_generator.GenerateCheckBox(ViewContext, For.ModelExplorer, For.Name, null, new { @class = "form-check-input", role = "switch" }));
            content.AppendHtml(_generator.GenerateHiddenForCheckbox(ViewContext, For.ModelExplorer, For.Name));
            content.AppendHtml(_generator.GenerateLabel(ViewContext, For.ModelExplorer, For.Name, Label, new { @class = "form-check-label" }));
            content.AppendHtml("</div>");
            AppendHintAndValidation(content, hint);
            content.AppendHtml("</div>");
        }
        else
        {
            content.AppendHtml(_generator.GenerateLabel(ViewContext, For.ModelExplorer, For.Name, Label, new { @class = "col-md-3 col-form-label" }));
            content.AppendHtml("<div class=\"col-md-9\">");

            if (!string.IsNullOrEmpty(Addon))
                content.AppendHtml("<div class=\"input-group\">");

            content.AppendHtml(GenerateInput(modelType));

            if (!string.IsNullOrEmpty(Addon))
            {
                content.AppendHtml("<span class=\"input-group-text\">");
                content.Append(Addon);
                content.AppendHtml("</span></div>");
            }

            AppendHintAndValidation(content, hint);
            content.AppendHtml("</div>");
        }

        output.Content.SetHtmlContent(content);
    }

    private IHtmlContent GenerateInput(Type modelType)
    {
        var attributes = new Dictionary<string, object> { ["class"] = "form-control" };
        if (ReadOnly)
            attributes["readonly"] = "readonly";

        if (Items is not null || modelType.IsEnum)
        {
            attributes["class"] = "form-select";
            var items = Items ?? Enum.GetNames(modelType).Select(n => new SelectListItem(n, n));
            return _generator.GenerateSelect(ViewContext, For.ModelExplorer, OptionLabel, For.Name, items, allowMultiple: false, attributes);
        }

        if (Rows > 0)
            return _generator.GenerateTextArea(ViewContext, For.ModelExplorer, For.Name, Rows, 0, attributes);

        if (modelType == typeof(decimal) || modelType == typeof(double))
        {
            attributes["type"] = "number";
            attributes["step"] = "0.01";
            attributes["min"] = "0";
        }
        else if (modelType == typeof(int) || modelType == typeof(long))
        {
            attributes["type"] = "number";
            attributes["step"] = "1";
        }

        if (!string.IsNullOrEmpty(InputType))
            attributes["type"] = InputType;

        var value = For.Model is IFormattable formattable
            ? formattable.ToString(modelType == typeof(decimal) ? "0.##" : null, System.Globalization.CultureInfo.InvariantCulture)
            : For.Model;

        return _generator.GenerateTextBox(ViewContext, For.ModelExplorer, For.Name, value, null, attributes);
    }

    private void AppendHintAndValidation(HtmlContentBuilder content, string? hint)
    {
        if (!string.IsNullOrEmpty(hint))
        {
            content.AppendHtml("<div class=\"form-text\">");
            content.Append(hint);
            content.AppendHtml("</div>");
        }

        var validation = _generator.GenerateValidationMessage(ViewContext, For.ModelExplorer, For.Name, null, "div", new { @class = "invalid-feedback d-block" });
        if (validation is not null)
            content.AppendHtml(validation);
    }
}
