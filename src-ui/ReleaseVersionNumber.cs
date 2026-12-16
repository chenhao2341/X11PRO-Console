using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace X11App
{
    // The repository prefixes tags with "v". The part after it follows SemVer 2.0.0.
    internal sealed class ReleaseVersionNumber : IComparable<ReleaseVersionNumber>
    {
        private static readonly Regex Syntax = new Regex(
            @"\A[vV]?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z",
            RegexOptions.CultureInvariant);
        private readonly string[] core;
        private readonly string[] preRelease;

        private ReleaseVersionNumber(Match match, string[] preRelease)
        {
            core = new[] { match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value };
            this.preRelease = preRelease;
        }

        internal bool IsPreRelease { get { return preRelease.Length != 0; } }

        internal static ReleaseVersionNumber Parse(string value)
        {
            if (String.IsNullOrEmpty(value) || value.Length > 128) return null;
            Match match = Syntax.Match(value);
            if (!match.Success) return null;
            string[] labels = match.Groups[4].Success ? match.Groups[4].Value.Split('.') : new string[0];
            if (labels.Any(label => label.Length > 1 && label[0] == '0' && IsNumeric(label))) return null;
            return new ReleaseVersionNumber(match, labels);
        }

        public int CompareTo(ReleaseVersionNumber other)
        {
            if (other == null) return 1;
            for (int i = 0; i < core.Length; i++)
            {
                int difference = CompareDigits(core[i], other.core[i]);
                if (difference != 0) return difference;
            }
            if (IsPreRelease != other.IsPreRelease) return IsPreRelease ? -1 : 1;
            for (int i = 0; i < Math.Min(preRelease.Length, other.preRelease.Length); i++)
            {
                string left = preRelease[i], right = other.preRelease[i];
                bool leftNumeric = IsNumeric(left), rightNumeric = IsNumeric(right);
                if (leftNumeric != rightNumeric) return leftNumeric ? -1 : 1;
                int difference = leftNumeric ? CompareDigits(left, right) : String.CompareOrdinal(left, right);
                if (difference != 0) return difference;
            }
            return preRelease.Length.CompareTo(other.preRelease.Length);
        }

        private static bool IsNumeric(string label)
        {
            return label.All(c => c >= '0' && c <= '9');
        }

        // Valid numeric identifiers have no leading zeroes. Length comparison avoids integer overflow.
        private static int CompareDigits(string left, string right)
        {
            return left.Length != right.Length ? left.Length.CompareTo(right.Length) : String.CompareOrdinal(left, right);
        }
    }
}
