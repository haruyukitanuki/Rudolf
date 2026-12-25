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

  /// <summary>
  ///   Number of holding-brake (抑速) positions in the negative power-handle range
  ///   (<c>PowerNotch = -1..-PHoldingBrakeNotches</c>), before N and power application.
  ///   <c>0</c> means none, null means unknown; negative power positions coexist with
  ///   <c>0..100</c> percentages when <c>PowerNotches = 0</c>. Reserved for HMI notch selection;
  ///   MUST NOT be repurposed.
  /// </summary>
  public int? PHoldingBrakeNotches;

  /// <summary>
  ///   Number of service brake notches, excluding <see cref="EbNotch" /> (e.g. B1..B7 = 7 with
  ///   <c>EbNotch = 8</c>). <c>0</c> means an unnotched brake handle using <c>0..100</c> percentages
  ///   (with <c>EbNotch = 101</c>); null means unknown.
  /// </summary>
  public int? BrakeNotches;

  /// <summary>
  ///   Number of holding-brake (抑速) positions in the negative brake-handle range, after N
  ///   and just before brake application; <c>0</c> means none, null means unknown. Usually
  ///   <c>0</c> or <c>1</c>, though any nonnegative count is valid. Reserved for HMI notch
  ///   selection; MUST NOT be repurposed.
  /// </summary>
  public int? BHoldingBrakeNotches;

  /// <summary>
  ///   Positive integer threshold representing EB for raw brake values (e.g. <c>8</c> for B1..B7 where
  ///   <c>BrakeNotches = 7</c>, or <c>101</c> for an unnotched handle using <c>0..100</c> percentages).
  ///   Raw brake values &gt;= <c>EbNotch</c> represent EB; null means unknown.
  /// </summary>
  public int? EbNotch;

  /// <summary>Air-compressor cut-in (start) pressure in kPa; <c>-1</c> when the train does not use an automatic compressor; null when unknown.</summary>
  public double? CpStartPressure;

  /// <summary>Air-compressor cut-out (stop) pressure in kPa; <c>-1</c> when the train does not use an automatic compressor; null when unknown.</summary>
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
