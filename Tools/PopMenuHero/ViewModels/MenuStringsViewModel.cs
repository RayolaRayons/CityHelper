using CityHelper.Tools.PopMenuHero.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CityHelper.Tools.PopMenuHero.ViewModels;

/// <summary>
/// The "Get Strings" window: the macro and bind strings that open the menu, updated as the fields are typed.
/// </summary>
public sealed partial class MenuStringsViewModel : ObservableObject
{
    public MenuStringsViewModel(string menuName)
    {
        _menuName = menuName;
    }

    /// <summary>The menu's file name (without .mnu). It starts as the open menu's, and can be changed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MacroText), nameof(BindText), nameof(CanCopyMacro), nameof(CanCopyBind))]
    private string _menuName;

    // --- Macro ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MacroText), nameof(CanCopyMacro))]
    private string _macroName = "";

    /// <summary>The texture name of the macro's icon (empty = a plain /macro).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MacroText))]
    private string _macroIcon = "";

    public string MacroText => MenuStrings.Macro(MenuName, MacroName, MacroIcon);

    public bool CanCopyMacro => MenuName.Trim().Length > 0 && MacroName.Trim().Length > 0;

    // --- Bind ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BindText), nameof(CanCopyBind))]
    private string _bindKey = "";

    public string BindText => MenuStrings.Bind(MenuName, BindKey);

    public bool CanCopyBind => MenuName.Trim().Length > 0 && BindKey.Trim().Length > 0;

    /// <summary>"Copied." after a string was copied.</summary>
    [ObservableProperty]
    private string _statusText = "";
}
