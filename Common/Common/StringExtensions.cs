using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace WW.Common
{
    public static class StringExtensions
    {
        public static bool BalancedSplit(this string instance, IEnumerable<char> splitChars, char open, char? close, char? escape, List<string> ranges)
        {
            int currentRangeStart = 0, balanceCount = 0;
            bool isEscaped = false, isSingleBalance = ((close == null) || (close == open));
            char effectiveClose = close ?? open;

            for (int i = 0; i < instance.Length; i++)
            {
                if (isEscaped)
                {
                    isEscaped = false;

                    continue;
                }

                char current = instance[i];

                if (escape.HasValue && (current == escape.Value))
                {
                    isEscaped = true;
                }
                else if (current == open)
                {
                    if (isSingleBalance)
                    {
                        balanceCount ^= 1;
                    }
                    else
                    {
                        balanceCount++;
                    }
                }
                else if (current == effectiveClose)
                {
                    balanceCount--;

                    if (balanceCount < 0)
                    {
                        return false;
                    }
                }
                else if ((balanceCount == 0) && splitChars.Contains(current))
                {
                    int rangeLength = i - currentRangeStart;

                    if (rangeLength > 0)
                    {
                        ranges.Add(instance.Substring(currentRangeStart, rangeLength));
                    }

                    currentRangeStart = i + 1;
                }
            }

            int lastRangeLength = instance.Length - currentRangeStart;

            if (lastRangeLength > 0)
            {
                ranges.Add(instance.Substring(currentRangeStart, lastRangeLength));
            }

            return true;
        }
    }
}
