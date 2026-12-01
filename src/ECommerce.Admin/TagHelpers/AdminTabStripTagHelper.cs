using System.Text.Encodings.Web;
using ECommerce.Admin.Tabs;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ECommerce.Admin.TagHelpers;

/// <summary>
/// Renders a Bootstrap tab strip whose tabs are declared with child <c>&lt;tab&gt;</c> elements, each
/// usually pointing to its own partial view, plus any tabs contributed by <see cref="IAdminTabProvider"/>s.
/// </summary>
/// <example>
/// <code>
/// &lt;admin-tabstrip name="product-edit"&gt;
///     &lt;tab title="Info" partial="_CreateOrUpdate.TabInfo" /&gt;
///     &lt;tab title="SEO" partial="_CreateOrUpdate.TabSeo" /&gt;
/// &lt;/admin-tabstrip&gt;
/// </code>
/// </example>
/// <remarks>
/// The active tab is posted back in a hidden field named <c>selected-tab-{name}</c>, so after a failed
/// form submission the user lands on the same tab. A <c>?tab=</c> query value works the same way.
/// </remarks>
[HtmlTargetElement("admin-tabstrip")]
[RestrictChildren("tab")]
public sealed class AdminTabStripTagHelper : TagHelper
{
    private readonly IEnumerable<IAdminTabProvider> _providers;
    private readonly IViewComponentHelper _viewComponents;
    private readonly IHtmlHelper _html;

    public AdminTabStripTagHelper(IEnumerable<IAdminTabProvider> providers, IViewComponentHelper viewComponents, IHtmlHelper html)
    {
        _providers = providers;
        _viewComponents = viewComponents;
        _html = html;
    }

    /// <summary>
    /// Identifies the tab strip. Providers use it to decide where their tabs belong.
    /// </summary>
    [HtmlAttributeName("name")]
    public string Name { get; set; } = "tabs";

    /// <summary>
    /// Model handed to tab providers. Defaults to the page model.
    /// </summary>
    [HtmlAttributeName("model")]
    public object? Model { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var tabs = new List<RenderedTab>();
        context.Items[typeof(AdminTabStripTagHelper)] = tabs;

        await output.GetChildContentAsync();

        await AddProviderTabsAsync(tabs);

        var ordered = tabs
            .Select(tab => tab with { Id = TabId(tab.Id) })
            .Select((tab, index) => (tab, index))
            .OrderBy(x => x.tab.Order)
            .ThenBy(x => x.index)
            .Select(x => x.tab)
            .ToList();

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "admin-tabstrip");
        output.Attributes.SetAttribute("data-tabstrip", Name);
        output.Content.SetHtmlContent(Render(ordered, ResolveSelectedTab(ordered)));
    }

    private async Task AddProviderTabsAsync(List<RenderedTab> tabs)
    {
        var model = Model ?? ViewContext.ViewData.Model;

        foreach (var tab in _providers.SelectMany(p => p.GetTabs(Name, model)))
        {
            IHtmlContent content;
            if (!string.IsNullOrEmpty(tab.ViewComponent))
            {
                ((IViewContextAware)_viewComponents).Contextualize(ViewContext);
                content = await _viewComponents.InvokeAsync(tab.ViewComponent, tab.Arguments);
            }
            else if (!string.IsNullOrEmpty(tab.Partial))
            {
                ((IViewContextAware)_html).Contextualize(ViewContext);
                content = await _html.PartialAsync(tab.Partial, tab.Model ?? model);
            }
            else
            {
                continue;
            }

            tabs.Add(new RenderedTab(TabId(tab.Id), tab.Title, content, tab.Order));
        }
    }

    private string ResolveSelectedTab(IReadOnlyList<RenderedTab> tabs)
    {
        var request = ViewContext.HttpContext.Request;
        var fieldName = SelectedFieldName;

        string? requested = request.HasFormContentType && request.Form.TryGetValue(fieldName, out var posted)
            ? posted.ToString()
            : request.Query["tab"].ToString();

        if (!string.IsNullOrEmpty(requested))
        {
            var match = tabs.FirstOrDefault(t => t.Id == requested || t.Id == TabId(requested));
            if (match is not null)
                return match.Id;
        }

        return tabs.FirstOrDefault()?.Id ?? string.Empty;
    }

    private string SelectedFieldName => $"selected-tab-{Name}";

    private string TabId(string id) => id.StartsWith(Name + "-", StringComparison.Ordinal) ? id : $"{Name}-{id}";

    private IHtmlContent Render(IReadOnlyList<RenderedTab> tabs, string selectedId)
    {
        var encoder = HtmlEncoder.Default;
        var html = new HtmlContentBuilder();

        html.AppendHtml($"<input type=\"hidden\" name=\"{encoder.Encode(SelectedFieldName)}\" value=\"{encoder.Encode(selectedId)}\" data-tab-state />");
        html.AppendHtml("<ul class=\"nav nav-tabs\" role=\"tablist\">");

        foreach (var tab in tabs)
        {
            var active = tab.Id == selectedId;
            var id = encoder.Encode(tab.Id);
            html.AppendHtml("<li class=\"nav-item\" role=\"presentation\">");
            html.AppendHtml($"<button type=\"button\" class=\"nav-link{(active ? " active" : string.Empty)}\" id=\"{id}-tab\" ");
            html.AppendHtml($"data-bs-toggle=\"tab\" data-bs-target=\"#{id}\" data-tab-id=\"{id}\" role=\"tab\" ");
            html.AppendHtml($"aria-controls=\"{id}\" aria-selected=\"{(active ? "true" : "false")}\">");
            html.Append(tab.Title);
            html.AppendHtml("</button></li>");
        }

        html.AppendHtml("</ul><div class=\"tab-content\">");

        foreach (var tab in tabs)
        {
            var active = tab.Id == selectedId;
            var id = encoder.Encode(tab.Id);
            html.AppendHtml($"<div class=\"tab-pane fade{(active ? " show active" : string.Empty)}\" id=\"{id}\" role=\"tabpanel\" aria-labelledby=\"{id}-tab\" tabindex=\"0\">");
            html.AppendHtml(tab.Content);
            html.AppendHtml("</div>");
        }

        html.AppendHtml("</div>");
        return html;
    }
}

internal sealed record RenderedTab(string Id, string Title, IHtmlContent Content, int Order);
