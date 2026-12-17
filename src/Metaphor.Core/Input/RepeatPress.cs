namespace Metaphor.Core.Input;

/// <summary>A press of the repeat binding (#1761): whether the keyboard made it, and the binding in force, a
/// virtual-key code on the keyboard and a mask of the game's pad buttons on a pad.</summary>
public readonly record struct RepeatPress(bool Keyboard, int Binding);
