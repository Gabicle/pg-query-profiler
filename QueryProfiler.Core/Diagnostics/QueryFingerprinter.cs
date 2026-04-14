using System.Text.RegularExpressions;

namespace QueryProfiler.Core.Diagnostics;

public static partial class QueryFingerprinter
{
  // Each regex has one job: find a type of literal value and replace it with ?

  // Matches Npgsql parameter markers: $1, $2, $3 ...
  [GeneratedRegex(@"\$\d+", RegexOptions.Compiled)]
  private static partial Regex NpgsqlParams();

  // Matches single-quoted strings: 'document', 'user:alice'
  [GeneratedRegex(@"'(?:[^'\\]|\\.)*'", RegexOptions.Compiled)]
  private static partial Regex StringLiterals();

  // Matches GUIDs: 550e8400-e29b-41d4-a716-446655440000
  // Must run before numeric literals or the numbers inside GUIDs get mangled
  [GeneratedRegex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b")]
  private static partial Regex GuidLiterals();

  // Matches integers and decimals: 42, 3.14
  [GeneratedRegex(@"\b\d+(\.\d+)?\b")]
  private static partial Regex NumericLiterals();

  // Collapses tabs, newlines, double spaces into a single space
  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();

  public static string Fingerprint(string sql)
  {
    if (string.IsNullOrWhiteSpace(sql))
      return string.Empty;

    var result = GuidLiterals().Replace(sql, "?");
    result = NpgsqlParams().Replace(result, "?");
    result = StringLiterals().Replace(result, "?");
    result = NumericLiterals().Replace(result, "?");
    result = Whitespace().Replace(result, " ").Trim();

    return result;
  }
}