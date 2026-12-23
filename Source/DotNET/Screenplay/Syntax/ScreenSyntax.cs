// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents what a toolbar item activates.
/// </summary>
public enum ToolbarItemKind
{
    /// <summary>
    /// The item target is unknown.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The item executes a command or behavior.
    /// </summary>
    Action = 1,

    /// <summary>
    /// The item navigates to a screen.
    /// </summary>
    Navigate = 2,

    /// <summary>
    /// The item opens a dialog template.
    /// </summary>
    Dialog = 3,

    /// <summary>
    /// The item opens the target screen as a dialog over the current screen.
    /// </summary>
    ScreenDialog = 4
}

/// <summary>
/// Represents a <c>screen</c> declaration - the user interface of a slice.
/// </summary>
/// <param name="Name">The name of the screen.</param>
/// <param name="File">The <see cref="FileReferenceSyntax"/> when the screen lives in an external file.</param>
/// <param name="Directives">The <see cref="ScreenDirectiveSyntax">directives</see> making up the screen body.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenSyntax(
    string Name,
    FileReferenceSyntax? File,
    IEnumerable<ScreenDirectiveSyntax> Directives,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the report-only description, distinct from the UI title.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the <c>available</c> gates of this screen; every one has to hold for it to be there.
    /// </summary>
    public IEnumerable<AvailableSyntax> Available { get; init; } = [];

    /// <summary>
    /// Gets what this screen contributes to contribution points elsewhere in the tree.
    /// </summary>
    public IEnumerable<ScreenContributionSyntax> Contributions { get; init; } = [];

    /// <summary>
    /// Gets the outlets this screen changes - <c>outlet &lt;name&gt; inherits|extends|overrides</c>.
    /// </summary>
    public IEnumerable<OutletSyntax> Outlets { get; init; } = [];

    /// <summary>
    /// Gets where the screen fits, in order of preference - <c>fits dialog, drawer, pane</c>. Empty when the screen does not say.
    /// </summary>
    public IEnumerable<ScreenFit> Fits { get; init; } = [];

    /// <summary>
    /// Gets the sketches, HTML mockup pages and images the screen carries, in authored order.
    /// </summary>
    public IEnumerable<ScreenVisualSyntax> Visuals { get; init; } = [];
}

/// <summary>
/// Represents the base of every directive in a screen body.
/// </summary>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public abstract record ScreenDirectiveSyntax(SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a <c>data</c> directive binding a read model through a query.
/// </summary>
/// <param name="Type">The <see cref="TypeRefSyntax"/> of the bound read model.</param>
/// <param name="Query">The name of the query providing the data.</param>
/// <param name="By">The optional parameter the query is keyed by.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenDataSyntax(TypeRefSyntax Type, string Query, string? By, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the <c>available</c> gates of this element; every one has to hold for it to be offered. They can only narrow what the bound query allows.
    /// </summary>
    public IEnumerable<AvailableSyntax> Available { get; init; } = [];

    /// <summary>Gets the constants passed to the query's filters.</summary>
    public IEnumerable<ScreenDataFilterSyntax> Filters { get; init; } = [];
}

/// <summary>Passes a constant to a caller-supplied query filter.</summary>
/// <param name="Argument">The name of the query's filter.</param>
/// <param name="Value">The value passed to the filter.</param>
/// <param name="Location">The location of the line that sets the filter.</param>
public record ScreenDataFilterSyntax(string Argument, ExpressionSyntax Value, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents an <c>action</c> directive exposing a command on the screen.
/// </summary>
/// <param name="Command">The name of the command the action invokes.</param>
/// <param name="Label">The optional display label.</param>
/// <param name="Navigate">The optional <see cref="ScreenNavigateSyntax"/> performed after the action.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenActionSyntax(string Command, string? Label, ScreenNavigateSyntax? Navigate, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the explicitly authored subject, or null for the contextual default.
    /// </summary>
    public ScreenActionSubjectKind? Subject { get; init; }

    /// <summary>
    /// Gets the explicitly authored command input bindings.
    /// </summary>
    public IEnumerable<InteractionArgumentSyntax> Inputs { get; init; } = [];

    /// <summary>
    /// Gets advisory presentation values; they do not change the action's subject or execution.
    /// </summary>
    public IEnumerable<PresentationValueSyntax> Presentation { get; init; } = [];

    /// <summary>
    /// Gets the <c>available</c> gates of this element; every one has to hold for it to be offered. They can only narrow what the bound command allows.
    /// </summary>
    public IEnumerable<AvailableSyntax> Available { get; init; } = [];
}

/// <summary>
/// Represents a <c>navigate to</c> directive.
/// </summary>
/// <param name="Screen">The name of the target screen.</param>
/// <param name="By">The optional parameter carried to the target screen.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenNavigateSyntax(string Screen, string? By, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the explicit route override, or <c>null</c> when navigation uses the target screen's default route.
    /// </summary>
    public string? Route { get; init; }

    /// <summary>
    /// Gets the named slot the destination opens in, or <c>null</c> for the default slot.
    /// </summary>
    public string? Slot { get; init; }

    /// <summary>
    /// Gets the route or navigation parameters supplied by the author.
    /// </summary>
    public IEnumerable<ScreenNavigationParameterSyntax> Parameters { get; init; } = [];
}

/// <summary>
/// Represents a <c>template</c> reference filling the named slots of a declared <see cref="ScreenTemplateSyntax"/>
/// or <see cref="DialogTemplateSyntax"/>.
/// </summary>
/// <param name="Name">The name of the referenced template.</param>
/// <param name="Slots">The <see cref="ScreenSlotSyntax">slots</see> being filled.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <remarks>
/// A screen is an instance: it names the structure it fills and provides the content. The structure it names
/// is a template - the application's <see cref="LayoutSyntax"/> is selected once by a <see cref="UiProfileSyntax"/>
/// rather than named per screen.
/// </remarks>
public record ScreenTemplateReferenceSyntax(string Name, IEnumerable<ScreenSlotSyntax> Slots, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the name of the blueprint package the template comes from (<c>template blueprint &lt;Blueprint&gt; &lt;Name&gt;</c>), or <c>null</c> for an own template.
    /// </summary>
    public string? Blueprint { get; init; }

    /// <summary>
    /// Gets the semver range of the blueprint the reference accepts (<c>version "^1.2"</c>), or <c>null</c> when it does not pin a version.
    /// </summary>
    public string? Version { get; init; }
}

/// <summary>
/// Represents a named slot within a template reference.
/// </summary>
/// <param name="Name">The name of the slot.</param>
/// <param name="Directives">The <see cref="ScreenDirectiveSyntax">directives</see> filling the slot.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenSlotSyntax(string Name, IEnumerable<ScreenDirectiveSyntax> Directives, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a <c>section</c> directive grouping related directives.
/// </summary>
/// <param name="Name">The name of the section.</param>
/// <param name="Directives">The <see cref="ScreenDirectiveSyntax">directives</see> in the section.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenSectionSyntax(string Name, IEnumerable<ScreenDirectiveSyntax> Directives, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a <c>title</c> directive.
/// </summary>
/// <param name="Text">The title text.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenTitleSyntax(string Text, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the screen-owned data path that supplies the title in place of <see cref="Text"/>, when authored.
    /// </summary>
    public UiBindingSyntax? Binding { get; init; }
}

/// <summary>
/// Represents a <c>show &lt;Screen&gt; by &lt;param&gt; from &lt;element&gt;.selection</c> directive in a template slot - the slot
/// shows another screen, keyed by what an element on this screen has selected.
/// </summary>
/// <param name="Screen">The name of the screen the slot shows.</param>
/// <param name="By">The parameter of the shown screen the selection supplies.</param>
/// <param name="Element">The table or component on this screen whose selection feeds the parameter.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenShowSyntax(string Screen, string By, string Element, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a <c>table</c> widget.
/// </summary>
/// <param name="Target">The collection or read model the table shows.</param>
/// <param name="Columns">The <see cref="ScreenColumnSyntax">columns</see> of the table.</param>
/// <param name="RowClick">The optional <see cref="ScreenNavigateSyntax"/> performed on row click.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenTableSyntax(
    string Target,
    IEnumerable<ScreenColumnSyntax> Columns,
    ScreenNavigateSyntax? RowClick,
    SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the optional search argument binding of the table.
    /// </summary>
    public ScreenTableSearchSyntax? Search { get; init; }

    /// <summary>
    /// Gets the behaviors attached inline to the table.
    /// </summary>
    public IEnumerable<BehaviorSyntax> Behaviors { get; init; } = [];

    /// <summary>
    /// Gets the named behaviors attached to the table with <c>uses</c>.
    /// </summary>
    public IEnumerable<UsesBehaviorSyntax> UsedBehaviors { get; init; } = [];
}

/// <summary>
/// Binds a table search box to a matching query filter.
/// </summary>
/// <param name="Query">The query supplying the table's data.</param>
/// <param name="Parameter">The name of the matching filter.</param>
/// <param name="Label">The optional search label.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the search directive.</param>
public record ScreenTableSearchSyntax(string Query, string Parameter, string? Label, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a column of a <c>table</c> widget.
/// </summary>
/// <param name="Property">The property shown in the column.</param>
/// <param name="Label">The optional display label.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenColumnSyntax(string Property, string? Label, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a <c>summary</c> widget.
/// </summary>
/// <param name="Target">The read model the summary shows.</param>
/// <param name="Fields">The <see cref="ScreenFieldSyntax">fields</see> of the summary.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenSummarySyntax(string Target, IEnumerable<ScreenFieldSyntax> Fields, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a field of a <c>summary</c> widget.
/// </summary>
/// <param name="Property">The property shown in the field.</param>
/// <param name="Label">The display label.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenFieldSyntax(string Property, string Label, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents an inline code block within a screen body.
/// </summary>
/// <param name="Code">The <see cref="CodeBlockSyntax"/> holding the code.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenCodeSyntax(CodeBlockSyntax Code, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a behavior attached where it was written - an inline <c>on</c> block, which is an anonymous
/// <see cref="BehaviorSyntax"/>.
/// </summary>
/// <param name="Behavior">The attached behavior.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the attachment.</param>
public record ScreenBehaviorSyntax(BehaviorSyntax Behavior, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a named behavior attached with <c>uses</c>.
/// </summary>
/// <param name="Uses">The attachment.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the attachment.</param>
public record ScreenUsesBehaviorSyntax(UsesBehaviorSyntax Uses, SourceLocation Location) : ScreenDirectiveSyntax(Location);

/// <summary>
/// Represents a <c>component &lt;Component&gt; &lt;Name&gt;</c> directive that instantiates a package component.
/// </summary>
/// <param name="Component">The dotted package component identity.</param>
/// <param name="Name">The stable authored instance name.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenComponentSyntax(string Component, string Name, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the exact stable id used by renderers and component bindings, or <c>null</c> when <see cref="Name"/> is the stable id.
    /// </summary>
    public string? StableId { get; init; }

    /// <summary>
    /// Gets the data context binding for the component.
    /// </summary>
    public UiBindingSyntax? Context { get; init; }

    /// <summary>
    /// Gets authored property bindings and literal values.
    /// </summary>
    public IEnumerable<ComponentPropertySyntax> Properties { get; init; } = [];

    /// <summary>
    /// Gets values exposed by this component instance to surrounding bindings.
    /// </summary>
    public IEnumerable<ComponentExposedValueSyntax> Exposes { get; init; } = [];

    /// <summary>
    /// Gets package-specific presentation hints.
    /// </summary>
    public IEnumerable<PresentationValueSyntax> Presentation { get; init; } = [];

    /// <summary>
    /// Gets the icon associated with the component instance.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Gets the slots authored inside the component, each filled with its own directives.
    /// </summary>
    public IEnumerable<ComponentSlotSyntax> Slots { get; init; } = [];

    /// <summary>
    /// Gets interactions attached to the component instance.
    /// </summary>
    public IEnumerable<BehaviorSyntax> Behaviors { get; init; } = [];

    /// <summary>
    /// Gets named behaviors attached to the component instance.
    /// </summary>
    public IEnumerable<UsesBehaviorSyntax> UsedBehaviors { get; init; } = [];
}

/// <summary>
/// Represents a component property value, either bound from data or supplied as a literal.
/// </summary>
/// <param name="Property">The component property path.</param>
/// <param name="Binding">The binding expression, or <c>null</c> when the value is literal.</param>
/// <param name="Value">The literal value, or <c>null</c> when the property is bound.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ComponentPropertySyntax(string Property, UiBindingSyntax? Binding, ExpressionSyntax? Value, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents an exposed component instance value.
/// </summary>
/// <param name="Name">The exposed value name.</param>
/// <param name="Binding">The binding expression that supplies the value.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ComponentExposedValueSyntax(string Name, UiBindingSyntax Binding, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a presentation hint for a component or toolbar item.
/// </summary>
/// <param name="Name">The presentation key.</param>
/// <param name="Value">The authored value.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record PresentationValueSyntax(string Name, string Value, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a slot nested inside a component - a region the component offers, filled with its own directives.
/// </summary>
/// <param name="Name">The slot name.</param>
/// <param name="Directives">The screen directives rendered inside the slot.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ComponentSlotSyntax(string Name, IEnumerable<ScreenDirectiveSyntax> Directives, SourceLocation Location) : SyntaxNode(Location);

/// <summary>
/// Represents a <c>toolbar</c> directive.
/// </summary>
/// <param name="Name">The toolbar name.</param>
/// <param name="Items">The toolbar items.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenToolbarSyntax(string Name, IEnumerable<ToolbarItemSyntax> Items, SourceLocation Location) : ScreenDirectiveSyntax(Location)
{
    /// <summary>
    /// Gets the buttons that invoke State Change slices - <c>button &lt;id&gt; title "..." slice &lt;Slice&gt;</c>.
    /// </summary>
    public IEnumerable<ToolbarButtonSyntax> Buttons { get; init; } = [];
}

/// <summary>
/// Represents <c>button &lt;id&gt; title "..." [slice &lt;Slice&gt;] [emphasis primary|secondary|quiet] [icon X]</c> - a toolbar button
/// that invokes a State Change slice, rendered as a task dialog over the page.
/// </summary>
/// <param name="Id">The id of the button, unique within the toolbar.</param>
/// <param name="Title">The title shown, as written - a quoted string's text or a <c>$strings.&lt;key&gt;</c> token.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <remarks>
/// The slice form of <c>item &lt;name&gt; action &lt;Command&gt;</c>: the slice names the command and the dialog template, so the
/// button needs no command of its own. A button without a slice is legal while designing and is reported as a warning.
/// </remarks>
public record ToolbarButtonSyntax(string Id, string Title, SourceLocation Location) : OutletItemSyntax(Id, Title, Location)
{
    /// <summary>
    /// Gets the choices for command inputs, in authored order.
    /// </summary>
    public IEnumerable<PropertyChoiceSyntax> Choices { get; init; } = [];

    /// <summary>
    /// Gets the dotted slice reference - <c>Module.Feature.Slice</c>, or any unambiguous suffix of it - or <c>null</c> when none is chosen yet.
    /// </summary>
    public string? Slice { get; init; }

    /// <summary>
    /// Gets the emphasis, or <c>null</c> for the toolbar default.
    /// </summary>
    public ToolbarEmphasis? Emphasis { get; init; }

    /// <summary>
    /// Gets the icon shown on the button, or <c>null</c>.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Gets the policies a caller must satisfy to see the button, or <c>null</c> when everyone who reaches the toolbar sees it.
    /// </summary>
    public AuthorizeSyntax? Authorize { get; init; }

    /// <summary>
    /// Gets the text the user confirms before the button opens its slice, or <c>null</c> when it opens at once.
    /// </summary>
    public string? Confirm { get; init; }

    /// <summary>
    /// Gets the built-in the button runs - <c>runs close</c>, <c>runs submit</c> or <c>runs refresh</c> - or <c>null</c> when it opens its slice.
    /// </summary>
    public string? Runs { get; init; }

    /// <summary>
    /// Gets what the button acts on - <c>for item</c> or <c>for screen</c> - or <c>null</c> when the outlet decides.
    /// </summary>
    public ScreenActionSubjectKind? Subject { get; init; }

    /// <summary>
    /// Gets how the button opens its slice - <c>runs</c>, <c>opens dialog</c>, <c>opens drawer</c> or <c>opens in slot &lt;name&gt;</c> -
    /// or <c>null</c> when it opens automatically, in the slice's first fit the page has free.
    /// </summary>
    public HookOpening? Opens { get; init; }

    /// <summary>
    /// Gets the slot <c>opens in slot &lt;name&gt;</c> names, or <c>null</c> when the button does not open in a slot.
    /// </summary>
    public string? OpensSlot { get; init; }

    /// <summary>
    /// Gets the <c>enabled when &lt;condition&gt;</c> condition, in the guarded-action condition grammar, or <c>null</c> when the button is always enabled.
    /// </summary>
    public ConditionSyntax? EnabledWhen { get; init; }
}

/// <summary>
/// Represents one toolbar item.
/// </summary>
/// <param name="Name">The stable item name.</param>
/// <param name="Kind">The kind of target.</param>
/// <param name="Target">The target command, behavior, screen or dialog template.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ToolbarItemSyntax(string Name, ToolbarItemKind Kind, string Target, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the choices for command inputs, in authored order.
    /// </summary>
    public IEnumerable<PropertyChoiceSyntax> Choices { get; init; } = [];

    /// <summary>
    /// Gets the explicit command subject or navigation selection requirement.
    /// </summary>
    public ScreenActionSubjectKind? Subject { get; init; }

    /// <summary>
    /// Gets the item label.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    /// Gets the icon shown for the item.
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Gets the text the user confirms before the item runs its command, or <c>null</c> when it runs at once.
    /// </summary>
    public string? Confirm { get; init; }

    /// <summary>
    /// Gets navigation or action parameters supplied by the item.
    /// </summary>
    public IEnumerable<ScreenNavigationParameterSyntax> Parameters { get; init; } = [];

    /// <summary>
    /// Gets package-specific presentation hints.
    /// </summary>
    public IEnumerable<PresentationValueSyntax> Presentation { get; init; } = [];

    /// <summary>
    /// Gets the <c>enabled when &lt;condition&gt;</c> condition, in the guarded-action condition grammar, or <c>null</c> when the item is always enabled.
    /// </summary>
    public ConditionSyntax? EnabledWhen { get; init; }
}

/// <summary>
/// Represents a navigation or toolbar parameter.
/// </summary>
/// <param name="Name">The parameter name.</param>
/// <param name="Binding">The binding expression.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ScreenNavigationParameterSyntax(string Name, UiBindingSyntax Binding, SourceLocation Location) : SyntaxNode(Location);
