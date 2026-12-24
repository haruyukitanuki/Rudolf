using Tanuden.Rudolf.Enums;

namespace Tanuden.Rudolf.Sections;

/// <summary>Driver-input state: handles, reverser, and automatic driving systems.</summary>
public class Controllers
{
  /// <summary>
  ///  Current power notch. For unnotched handles (<c>powerNotches = 0</c>) non-holding values are an
  ///  integer 0 to 100 giving the percentage applied (0 released, 100 full application). Negative values
  ///  <c>-1..-pHoldingBrakeNotches</c> represent power-handle holding-brake positions, before N and
  ///  power application. Holding-brake counts and negative values are reserved for HMI notch selection
  ///  and MUST NOT be repurposed. See <see cref="Tanuden.Rudolf.Profile.VehicleCapabilities" />.
  /// </summary>
  public int PowerNotch;

  /// <summary>
  ///  Current brake notch. Value 999 (<see cref="Tanuden.Rudolf.Input.SetBrakeNotchCommand.EB" />) represents
  ///  EB (Emergency) regardless of train type. For unnotched handles (<c>brakeNotches = 0</c>) non-holding
  ///  values (other than 999 for EB) are an integer 0 to 100 giving the percentage applied
  ///  (0 released, 100 full application).
  ///  Negative values <c>-1..-bHoldingBrakeNotches</c> represent brake-handle holding-brake positions,
  ///  after N and just before brake application. Positive values (other than 999) are service brake notches
  ///  or percentages and are not shifted by <c>bHoldingBrakeNotches</c>. Holding-brake counts and negative
  ///  values are reserved for HMI notch selection and MUST NOT be repurposed.
  ///  See <see cref="Tanuden.Rudolf.Profile.VehicleCapabilities" />.
  /// </summary>
  public int BrakeNotch;

  /// <summary>Reverser position. See <see cref="Tanuden.Rudolf.Enums.Reverser" />.</summary>
  public Reverser Reverser;

  /// <summary>Auto Train Operation state; null when the vehicle has no ATO.</summary>
  public AtoState? Ato;

  /// <summary>Train Automatic Stop Controller state; null when the vehicle has no TASC.</summary>
  public TascState? Tasc;

  /// <summary>Which deadman/EB channel is currently engaged; null when nothing is engaged or the sim doesn't model deadman.</summary>
  public EBDeadmanMethod? Deadman;
}

/// <summary>ATO state.</summary>
public class AtoState
{
  /// <summary>True when ATO is engaged and currently driving.</summary>
  public bool Active;

  /// <summary>The notch ATO is currently commanding; null when ATO is not asserting a value.</summary>
  public int? Notch;
}

/// <summary>Train Automatic Stop Control state.</summary>
public class TascState
{
  /// <summary>True when TASC is engaged.</summary>
  public bool Active;

  /// <summary>The brake notch TASC is currently commanding; null when not asserting.</summary>
  public int? Notch;

  /// <summary>True during the final low-speed alignment phase against the platform stop marker.</summary>
  public bool Inching;
}
