using System;
using CityHelper.Tools.PopMenuHero.Core;

namespace CityHelper.Tools.PopMenuHero.ViewModels;

/// <summary>What the game-style preview window shows: the menu file, and the node selected in the editor.</summary>
public sealed class GamePreviewViewModel
{
    /// <summary>True while the window is open (the editor skips the work otherwise).</summary>
    public bool IsOpen { get; set; }

    public MnuFile? File { get; private set; }
    public MnuNode? Selected { get; private set; }

    public event Action? Changed;

    public void Set(MnuFile file, MnuNode? selected)
    {
        File = file;
        Selected = selected;
        Changed?.Invoke();
    }
}
