using System;
using System.Reflection;

namespace Tanuden.Rudolf;

/// <summary>Package-wide constants for the Rudolf wire schema.</summary>
public static class Constants
{
  /// <summary>Rudolf schema version emitted on the wire as <c>schemaVersion</c>.</summary>
  public static readonly string SchemaVersion = ReadSchemaVersion();

  private static string ReadSchemaVersion()
  {
    foreach (var attribute in typeof(Constants).Assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
    {
      if (attribute is AssemblyMetadataAttribute { Key: "RudolfVersion", Value: { Length: > 0 } value })
      {
        return value;
      }
    }

    throw new InvalidOperationException("Assembly metadata 'RudolfVersion' is missing.");
  }
}
