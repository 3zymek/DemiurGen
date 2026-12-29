using System.Text;

namespace demiur;

internal static class StringHasher
{
    public static uint Hash(string value)
    {
        unchecked
        {
            uint hash = 2166136261U;
            foreach (byte b in Encoding.UTF8.GetBytes(value)) { hash ^= b; hash *= 16777619U; }
            return hash;
        }
    }
}
