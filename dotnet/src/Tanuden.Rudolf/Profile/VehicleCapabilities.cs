using Tanuden.Rudolf.Enums;

namespace Tanuden.Rudolf.Profile;

/// <summary>
///   Static control-hardware description for the vehicle (mascon layout, notch counts, holding brake,
///   air-compressor governor pressures). Distinct from <see cref="SimulatorProfile.Capabilities" />, which
///   declares which live <see cref="OutputDataFrame" /> fields the adapter populates. Every field is
///   nullable: <c>null</c> means the sim has no value for it right now.
/// </summary>
public class VehicleCapabilities
{
  /// <summary>Master-controller handle layout; null when unknown.</summary>
  public MasconType? MasconType;

  /// <summary>Brake-handle behaviour; null when unknown.</summary>
  public MasconBrakeType? MasconBrakeType;

  /// <summary>Number of power notches (e.g. P1..P5 = 5); <c>0</c> means an unnotched power handle; null when unknown.</summary>
  public int? PowerNotches;

  /// <summary>Number of service brake notches (e.g. B1..B7 = 7); <c>0</c> means an unnotched brake handle; null when unknown.</summary>
  public int? BrakeNotches;

  /// <summary>
  ///   Signed notch value representing EB in the SetNotch encoding (e.g. <c>-8</c>, NOT the sentinel); null when unknown.
  /// </summary>
  public int? EbNotch;

  /// <summary>
  ///   Number of holding-brake (抑速) notches; <c>0</c> none, null unknown, <c>1</c> a single hold-brake
  ///   position after N and before service brake notches start, values above <c>1</c> refer to negative
  ///   power-notch values.
  /// </summary>
  public int? HoldingBrakeNotches;

  /// <summary>Air-compressor cut-in (start) pressure in kPa; null when unknown.</summary>
  public double? CpStartPressure;

  /// <summary>Air-compressor cut-out (stop) pressure in kPa; null when unknown.</summary>
  public double? CpStopPressure;

  /// <summary>SAP emergency brake pressure in kPa; null when unknown.</summary>
  public double? SapEbPressure;

  /// <summary>Maximum SAP service brake pressure in kPa; null when unknown.</summary>
  public double? SapMaxServicePressure;

  /// <summary>CP pressure gauge minimum display bound in kPa for HMI rendering; null when unknown.</summary>
  public double? CpGaugeMinPressure;

  /// <summary>CP pressure gauge maximum display bound in kPa for HMI rendering; null when unknown.</summary>
  public double? CpGaugeMaxPressure;
}
