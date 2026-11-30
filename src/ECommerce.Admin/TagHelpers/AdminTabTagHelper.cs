using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ECommerce.Admin.TagHelpers;

/// <summary>
/// One tab of an <c>admin-tabstrip</c>. Content comes from <see cref="Partial"/> when set,
/// otherwise from the element's own body.
/// </summary>
[HtmlTargetElement("tab", ParentTag = "admin-tabstrip")]
public sealed class AdminTabTagHelper : TagHelper
{
    private readonly IHtmlHelper _html;

    public AdminTabTagHelper(IHtmlHelper html)
    {
        _html = html;
    }

    [HtmlAttributeName("title")]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Stable id used in the URL (<c>?tab=</c>) and the posted state. Derived from the title when omitted.
    /// </summary>
    [HtmlAttributeName("id")]
    public string? Id { get; set; }

    [HtmlAttributeName("partial")]
    public string? Partial { get; set; }

    /// <summary>
    /// Model for the partial. Defaults to the page model.
    /// </summary>
    [HtmlAttributeName("model")]
    public object? Model { get; set; }

    [HtmlAttributeName("order")]
    public int? TabOrder { get; set; }

    /// <summary>
    /// Set to false to hide the tab, e.g. when the user lacks a permission.
    /// </summary>
    [HtmlAttributeName("visible")]
    public bool Visible { get; set; } = true;

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.SuppressOutput();

        if (!Visible || context.Items[typeof(AdminTabStripTagHelper)] is not List<RenderedTab> tabs)
            return;

        Microsoft.AspNetCore.Html.IHtmlContent content;
        if (!string.IsNullOrEmpty(Partial))
        {
            ((IViewContextAware)_html).Contextualize(ViewContext);
            content = await _html.PartialAsync(Partial, Model ?? ViewContext.ViewData.Model);
        }
        else
        {
            content = await output.GetChildContentAsync();
        }

        var id = string.IsNullOrWhiteSpace(Id) ? Application.Services.SlugGenerator.Generate(Title) : Id;
        tabs.Add(new RenderedTab(id, Title, content, TabOrder ?? (tabs.Count + 1) * 10));
    }
}
