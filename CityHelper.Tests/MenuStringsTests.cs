using CityHelper.Tools.PopMenuHero.Core;
using CityHelper.Tools.PopMenuHero.ViewModels;
using Xunit;

namespace CityHelper.Tests;

/// <summary>PopMenu Hero's Get Strings: the macro and bind commands that open a menu.</summary>
public class MenuStringsTests
{
    [Fact]
    public void A_macro_without_an_icon_is_macro_with_the_display_name_and_the_popmenu_command()
    {
        Assert.Equal("/macro \"Heroes\" \"popmenu HeroMenu\"", MenuStrings.Macro("HeroMenu", "Heroes", ""));
        Assert.Equal("/macro \"Heroes\" \"popmenu HeroMenu\"", MenuStrings.Macro("HeroMenu", "Heroes", "   "));     // a blank icon is no icon
    }

    [Fact]
    public void A_macro_with_an_icon_is_macro_image_with_the_icon_first()
    {
        Assert.Equal("/macro_image \"ArchetypeIcon_Blaster\" \"Heroes\" \"popmenu HeroMenu\"",
                     MenuStrings.Macro("HeroMenu", "Heroes", "ArchetypeIcon_Blaster"));
    }

    [Fact]
    public void A_bind_is_bind_with_the_key_and_the_popmenu_command()
    {
        Assert.Equal("/bind \"SHIFT+F1\" \"popmenu HeroMenu\"", MenuStrings.Bind("HeroMenu", "SHIFT+F1"));
    }

    [Fact]
    public void A_menu_name_with_spaces_stays_inside_the_quotes()
    {
        Assert.Equal("/bind \"F2\" \"popmenu My Menu\"", MenuStrings.Bind("My Menu", "F2"));
        Assert.Equal("/macro \"Go\" \"popmenu My Menu\"", MenuStrings.Macro("My Menu", "Go", ""));
    }

    [Fact]
    public void Missing_values_show_as_placeholders()
    {
        Assert.Equal("/macro \"<displayname>\" \"popmenu <menuname>\"", MenuStrings.Macro("", "", ""));
        Assert.Equal("/bind \"<key>\" \"popmenu <menuname>\"", MenuStrings.Bind("", ""));
    }

    [Fact]
    public void A_double_quote_in_a_name_wraps_it_in_the_escape_marks_instead_of_outside_quotes()
    {
        Assert.Equal("/macro <& Bob's \"menu\" &> \"popmenu M\"", MenuStrings.Macro("M", "Bob's \"menu\"", ""));
        Assert.Equal("/macro_image \"icon\" <& a\"b &> \"popmenu M\"", MenuStrings.Macro("M", "a\"b", "icon"));
        Assert.Equal("/bind <& a\"b &> \"popmenu M\"", MenuStrings.Bind("M", "a\"b"));
    }

    [Fact]
    public void The_menu_name_is_the_file_name_without_the_extension_or_else_the_first_menus_name()
    {
        Assert.Equal("HeroMenu", MenuStrings.NameFor(@"C:\Games\Homecoming\data\texts\English\menus\HeroMenu.mnu", "Something Else"));
        Assert.Equal("Hero Menu", MenuStrings.NameFor(null, "Hero Menu"));                // not saved yet: the name its file would get
        Assert.Equal("HeroMenu", MenuStrings.NameFor("", "Hero:Menu?"));                  // characters a file name can't have are dropped
        Assert.Equal("", MenuStrings.NameFor(null, null));
    }

    [Fact]
    public void The_strings_update_as_the_fields_change()
    {
        var vm = new MenuStringsViewModel("HeroMenu");
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.False(vm.CanCopyMacro);                           // nothing to copy until there is a display name
        Assert.False(vm.CanCopyBind);

        vm.MacroName = "Heroes";
        Assert.Equal("/macro \"Heroes\" \"popmenu HeroMenu\"", vm.MacroText);
        Assert.True(vm.CanCopyMacro);
        Assert.Contains("MacroText", changed);

        vm.MacroIcon = "ArchetypeIcon_Blaster";
        Assert.Equal("/macro_image \"ArchetypeIcon_Blaster\" \"Heroes\" \"popmenu HeroMenu\"", vm.MacroText);

        vm.MacroIcon = "";
        Assert.Equal("/macro \"Heroes\" \"popmenu HeroMenu\"", vm.MacroText);

        vm.BindKey = "SHIFT+F1";
        Assert.Equal("/bind \"SHIFT+F1\" \"popmenu HeroMenu\"", vm.BindText);
        Assert.True(vm.CanCopyBind);
        Assert.Contains("BindText", changed);
    }

    [Fact]
    public void Changing_the_menu_name_changes_both_strings()
    {
        var vm = new MenuStringsViewModel("Old") { MacroName = "Go", BindKey = "F2" };

        vm.MenuName = "New";

        Assert.Equal("/macro \"Go\" \"popmenu New\"", vm.MacroText);
        Assert.Equal("/bind \"F2\" \"popmenu New\"", vm.BindText);
    }

    [Fact]
    public void Nothing_can_be_copied_without_a_menu_name()
    {
        var vm = new MenuStringsViewModel("") { MacroName = "Go", BindKey = "F2" };

        Assert.False(vm.CanCopyMacro);
        Assert.False(vm.CanCopyBind);
        Assert.Contains("<menuname>", vm.MacroText);
    }
}
