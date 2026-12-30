using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>Turns the game's own sandbox build menu on or off for a game that has already started.</summary>
public sealed class SandboxSwitch
{
    private readonly XElement _difficulty;

    private SandboxSwitch(XElement difficulty)
    {
        _difficulty = difficulty;
        SavedIsOn = IsOn = (string?)difficulty.Attribute("sandbox") == "true";
    }

    public bool SavedIsOn { get; }
    public bool IsOn { get; set; }
    public bool IsChanged => IsOn != SavedIsOn;

    /// <returns>Null when the save has no difficulty settings to put it in.</returns>
    internal static SandboxSwitch? Find(XElement game) =>
        game.Element("settings")?.Element("diff") is { } difficulty ? new SandboxSwitch(difficulty) : null;

    internal void Apply() => _difficulty.SetAttributeValue("sandbox", IsOn ? "true" : "false");
}
