using Content.RoleEditor.Editing;
using Content.RoleEditor.Sources;
using Content.Shared._Eclipse.Roles;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Client.UserInterface.CustomControls;

namespace Content.RoleEditor.UI;

/// <summary>
/// What the window's tabs share: the preview character, its gear and the results of the role checks.
/// </summary>
public sealed class RoleEditorData
{
    public readonly PrototypeSourceIndex Sources = new();

    /// <summary>
    /// The edits that aren't saved yet.
    /// </summary>
    public EditSession Session = default!;

    /// <summary>
    /// Whether the tabs show their edit controls.
    /// </summary>
    public bool Editing;

    /// <summary>
    /// Makes an edit and refreshes the window, or shows why it failed.
    /// </summary>
    public Action<Action<EditBatch>> Edit = default!;

    /// <summary>
    /// Shows a problem at the top of the window.
    /// </summary>
    public Action<string> ShowError = default!;

    /// <summary>
    /// The roles that aren't hidden, without duplicates and in list order. Ignores the search.
    /// </summary>
    public readonly List<JobPrototype> ListedJobs = new();

    /// <summary>
    /// Problems found per job id.
    /// </summary>
    public readonly Dictionary<string, List<RoleAuditIssue>> Issues = new();

    /// <summary>
    /// The checks for the current prototypes, replaced on every reload.
    /// </summary>
    public RoleAudit Audit = default!;

    /// <summary>
    /// The character shown in the preview.
    /// </summary>
    public HumanoidCharacterProfile Profile = new();

    /// <summary>
    /// What the preview character got from the selected role and loadout.
    /// </summary>
    public List<ResolvedGearItem> Gear = new();

    /// <summary>
    /// The inventory slots of the preview character.
    /// </summary>
    public IReadOnlyList<SlotDefinition> Slots = [];

    /// <summary>
    /// Shows gear on top of what the preview character wears, or takes it off again when null.
    /// </summary>
    public Action<IEquipmentLoadout?> Highlight = default!;

    /// <summary>
    /// A window about the selected role, which closes when the role is shown anew.
    /// </summary>
    public BaseWindow? RoleWindow;
}
