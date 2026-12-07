using GameLibrary.Enumerations;
using MercuryLibrary.WinUI3Components;
using VirtualKey = Windows.System.VirtualKey;

namespace GameLibrary.Models.Skits;

/// <summary>
/// Skits (DialogueSystem.md 11.7), kept in Settings\Skits.data: short party chats offered on the road. A skit is a
/// conversation of Kind Skit; these settings say how they're offered. An optional module: a game with no skits never
/// shows any of it.
/// </summary>
public partial class SkitSettings : PropertyChangedUpdater
{
    #region Properties

    public bool Enabled
    {
        get;
        set => SetField(ref field, value);
    } = true;

    // plays the skit the prompt offers
    public VirtualKey PromptKey
    {
        get;
        set => SetField(ref field, value);
    } = DefaultPromptKey;

    // ends a skit early: once it has been seen, or always with AllowSkip
    public VirtualKey SkipKey
    {
        get;
        set => SetField(ref field, value);
    } = DefaultSkipKey;

    // the word on the prompt and the banner
    public string Word
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? DefaultWord : value.Trim());
    } = DefaultWord;

    public ScreenCorner PromptCorner
    {
        get;
        set => SetField(ref field, value);
    } = ScreenCorner.BottomRight;

    // how long an optional prompt stays, when the skit doesn't set its own
    public int PromptSeconds
    {
        get;
        set => SetField(ref field, Math.Max(1, value));
    } = 10;

    // seconds the player is free on the field between one skit ending (or its prompt going away) and the next prompt
    public int CooldownSeconds
    {
        get;
        set => SetField(ref field, Math.Max(0, value));
    } = 45;

    // where this location tag is on, no skit is offered (talking may still be allowed)
    public string NoSkitTag
    {
        get;
        set => SetField(ref field, string.IsNullOrWhiteSpace(value) ? DefaultNoSkitTag : value.Trim());
    } = DefaultNoSkitTag;

    // a skit can be skipped the first time it's seen; off, only a skit seen before can be
    public bool AllowSkip
    {
        get;
        set => SetField(ref field, value);
    }

    // the game's menu has a Skits page to watch seen skits again (comes with the game menu)
    public bool ShowLogMenu
    {
        get;
        set => SetField(ref field, value);
    } = true;

    #endregion

    #region Constants

    public const VirtualKey DefaultPromptKey = VirtualKey.Q;

    public const VirtualKey DefaultSkipKey = VirtualKey.Escape;

    public const string DefaultWord = "Skit";

    public const string DefaultNoSkitTag = "no_skit";

    #endregion
}
