using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeathNoteBR.Core
{
    /// <summary>
    /// Generates unique 4-6 letter aliases for Human players at match start.
    /// </summary>
    public static class AliasGenerator
    {
        private const string Consonants = "BCDFGHJKLMNPQRSTVWXZ";
        private const string Vowels = "AEIOU";

        public static string GenerateUniqueAlias(HashSet<string> usedAliases)
        {
            const int maxAttempts = 200;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int length = Random.Range(4, 7); // 4 to 6 letters
                var sb = new StringBuilder(length);
                bool useConsonant = Random.value > 0.35f;

                for (int i = 0; i < length; i++)
                {
                    string pool = useConsonant ? Consonants : Vowels;
                    sb.Append(pool[Random.Range(0, pool.Length)]);
                    useConsonant = !useConsonant;
                }

                string alias = sb.ToString();
                if (usedAliases.Add(alias))
                {
                    return alias;
                }
            }

            // Guaranteed fallback if random collisions ever exhaust attempts
            string fallback = $"P{Random.Range(100, 999)}";
            usedAliases.Add(fallback);
            return fallback;
        }
    }
}
