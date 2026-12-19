using Tanuden.Rudolf.Enums;

namespace Tanuden.Rudolf.Input;

/// <summary>Set the combined power/brake notch (single-handle vehicles).</summary>
public class SetNotchCommand : Command
{
  /// <summary>Reserved emergency sentinel; any <see cref="Value" /> &lt;= <c>EB</c> is treated as Emergency regardless of <see cref="Relative" />.</summary>
  public const int EB = -999;

  /// <summary>
  ///   When <see cref="Relative" /> is false (absolute): 0 = N; positive values are power
  ///   (+1..+powerNotches notched, or +1..+100 percent when <c>powerNotches = 0</c>); negative values are
  ///   brake (-1..-brakeNotches notched, or percentages when <c>brakeNotches = 0</c>).
  ///   When <c>holdingBrakeNotches = 1</c>, -1 is reserved for the single hold-brake position after N
  ///   and brake values start at -2 (-2 = B1 or 1%, up to -101 for 100%).
  ///   When <see cref="Relative" /> is true: a signed delta in the same units.
  ///   Negative power-notch hold-brake positions (<c>holdingBrakeNotches &gt; 1</c>) are ignored by
  ///   SetNotch and remain exclusive to SetPowerNotch.
  ///   Any value &lt;= <see cref="EB" /> is Emergency regardless of <see cref="Relative" />.
  /// </summary>
  public int Value;

  /// <summary>When true, <see cref="Value" /> is a signed step delta instead of an absolute notch; default false.</summary>
  public bool? Relative;
}

/// <summary>Set the power notch (two-handle vehicles).</summary>
public class SetPowerNotchCommand : Command
{
  /// <summary>
  /// 0 = neutral.
  /// Positive integers are P1, P2, ... up to the vehicle's capability.
  /// When <c>powerNotches = 0</c>, the value is an integer 0 to 100 giving the requested percentage applied.
  /// Negative values select manual hold-brake positions, defined by <c>holdingBrakeNotches</c>.
  /// </summary>
  public int Value;
}

/// <summary>Set the brake notch (two-handle vehicles).</summary>
public class SetBrakeNotchCommand : Command
{
  /// <summary>
  /// 0 = release.
  /// Positive integers are B1, B2, ... up to EB.
  /// Negative integers may have sim-specific uses.
  /// When <c>brakeNotches = 0</c>, the value is an integer 0 to 100 giving the requested percentage applied.
  /// When <c>holdingBrakeNotches = 1</c>, value 1 means the hold brake is active and service brake notches start at 2.
  /// When <c>holdingBrakeNotches &gt; 1</c>, value 1 is the first service brake notch because hold-brake positions use negative power-notch values.
  /// </summary>
  public int Value;
}

/// <summary>Set the Service Application Pressure on a self-lapping brake handle (SAP/自弁).</summary>
public class SetBrakeSAPCommand : Command
{
  /// <summary>
  /// Pressure target in kPa: <c>0</c> is the minimum; service pressure runs from 0 to
  /// <see cref="Tanuden.Rudolf.Profile.VehicleCapabilities.SapMaxServicePressure" /> and emergency is
  /// <see cref="Tanuden.Rudolf.Profile.VehicleCapabilities.SapEbPressure" />, per vehicle capabilities.
  /// </summary>
  public double KPa;
}

/// <summary>Set the reverser position.</summary>
public class SetReverserCommand : Command
{
  /// <summary>Target reverser position.</summary>
  public Reverser Value;
}

/// <summary>Press, release, or toggle a discrete cab button.</summary>
public class SetButtonCommand : Command
{
  /// <summary>Which button: a <see cref="VehicleAction" /> or <see cref="GameAction" /> name, or a custom action string.</summary>
  public string Action = string.Empty;

  /// <summary>True = pressed/on; false = released/off.</summary>
  public bool State;
}

/// <summary>Set the wiper mode.</summary>
public class SetWiperCommand : Command
{
  /// <summary>Target wiper mode.</summary>
  public Wiper State;
}

/// <summary>Set the notch requested by an external ATO controller.</summary>
public class SetAtoNotchCommand : Command
{
  /// <summary>Signed combined notch in the same encoding as <see cref="SetNotchCommand.Value" />.</summary>
  public int Value;
}

/// <summary>Hold or release a deadman/EB channel.</summary>
public class SetDeadmanCommand : Command
{
  /// <summary>True while the channel is held; false when released.</summary>
  public bool Holding;

  /// <summary>Which channel (hand/foot/EB).</summary>
  public EBDeadmanMethod Method;
}
