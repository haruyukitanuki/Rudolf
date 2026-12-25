using Tanuden.Rudolf.Enums;

namespace Tanuden.Rudolf.Input;

/// <summary>Set the combined power/brake notch (single-handle vehicles).</summary>
public class SetNotchCommand : Command
{
  /// <summary>
  ///   Reserved emergency sentinel (<c>-999</c>). Any <see cref="Value" /> &lt;= <c>EB</c> selects
  ///   Emergency regardless of <see cref="Relative" />; this sentinel is only a fallback for consumers
  ///   that do not know <c>ebNotch</c> or want a guaranteed Emergency value.
  /// </summary>
  public const int EB = -999;

  /// <summary>
  ///   SetNotch always targets a single-handle mascon.
  ///   When <see cref="Relative" /> is false (absolute): 0 = N; positive values are power
  ///   (+1..+powerNotches notched, or +1..+100 percent when <c>powerNotches = 0</c>); negative values are
  ///   the brake side of the single handle. <c>bHoldingBrakeNotches</c> reserves -1..-b for holding-brake
  ///   positions; service brake values start at -(b+1) (-(b+1) = B1 or 1%, through -(b+100) = 100% when
  ///   <c>brakeNotches = 0</c>). The vehicle EB threshold is <c>-(ebNotch + bHoldingBrakeNotches)</c>,
  ///   and values at or below it select Emergency.
  ///   When <see cref="Relative" /> is true: a signed delta in the same units.
  ///   Power-handle holding positions (<c>pHoldingBrakeNotches</c>) are ignored by SetNotch and remain
  ///   exclusive to SetPowerNotch.
  ///   Holding-brake counts and negative values are reserved for HMI notch selection and MUST NOT be
  ///   repurposed.
  ///   <see cref="EB" /> (-999) and any value &lt;= -999 still select Emergency regardless of
  ///   <see cref="Relative" />; the sentinel is only a fallback for consumers that do not know
  ///   <c>ebNotch</c> or want a guaranteed Emergency value.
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
  /// When <c>powerNotches = 0</c>, nonnegative values are an integer 0 to 100 giving the requested percentage applied.
  /// Negative values -1..-pHoldingBrakeNotches select power-handle holding-brake positions.
  /// </summary>
  public int Value;
}

/// <summary>Set the brake notch (two-handle vehicles).</summary>
public class SetBrakeNotchCommand : Command
{
  /// <summary>
  /// 0 = release.
  /// Raw values &gt;= <c>vehicle.capabilities.ebNotch</c> select Emergency.
  /// Positive values below <c>ebNotch</c> are service brake notches B1, B2, ...
  /// When <c>brakeNotches = 0</c>, nonnegative service values are an integer 0 to 100 giving the
  /// requested percentage applied, and EB is 101.
  /// Negative values -1..-bHoldingBrakeNotches select brake-handle holding-brake positions.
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
