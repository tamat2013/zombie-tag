// The parts of src/services/authService.ts that need no network: checking what was typed, the error codes and their
// texts (auth.json), and the accounts kept on the device when there is no Firebase.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public sealed class AuthError : Exception
    {
        public string Code { get; }
        public AuthError(string code) : base(code) => Code = code;
    }

    public static class Accounts
    {
        static readonly Regex Email = new Regex(@"^\S+@\S+\.\S+$");

        public static string Clean(string email) => (email ?? "").Trim().ToLowerInvariant();

        public static void Validate(string email, string password)
        {
            if (!Email.IsMatch(email)) throw new AuthError("auth/invalid-email");
            if ((password ?? "").Length < 6) throw new AuthError("auth/weak-password");
        }

        public static void ValidateReset(string email)
        {
            if (email.Length == 0) throw new AuthError("auth/missing-email");
            if (!Email.IsMatch(email)) throw new AuthError("auth/invalid-email");
        }

        /** The name used when none was typed. */
        public static string NameFrom(string email) => string.IsNullOrEmpty(email) ? "Player" : email.Split('@')[0];

        /** The same hash as the regular game (Math.imul over the UTF-16 units). Local accounts only. */
        public static string Hash(string text)
        {
            unchecked
            {
                var h1 = (int)0xdeadbeef;
                var h2 = 0x41c6ce57;
                foreach (var c in text)
                {
                    h1 = (h1 ^ c) * (int)2654435761;
                    h2 = (h2 ^ c) * 1597334677;
                }
                var hex = ((uint)h2).ToString("x") + ((uint)h1).ToString("x");
                return hex.PadLeft(16, '0');
            }
        }

        /** A message of the Firebase REST API ("EMAIL_EXISTS", "WEAK_PASSWORD : ...") as the SDK's error code. */
        public static string FromFirebase(string message)
        {
            switch ((message ?? "").Split(' ', ':')[0])
            {
                case "EMAIL_EXISTS": return "auth/email-already-in-use";
                case "EMAIL_NOT_FOUND":
                case "INVALID_PASSWORD":
                case "INVALID_LOGIN_CREDENTIALS":
                case "USER_DISABLED": return "auth/invalid-credential";
                case "WEAK_PASSWORD": return "auth/weak-password";
                case "INVALID_EMAIL": return "auth/invalid-email";
                case "MISSING_EMAIL": return "auth/missing-email";
                case "TOO_MANY_ATTEMPTS_TRY_LATER": return "auth/too-many-requests";
                case "OPERATION_NOT_ALLOWED":
                case "ADMIN_ONLY_OPERATION": return "auth/operation-not-allowed";
                default: return message;
            }
        }

        /** The text for an error code; `auth` is auth.json. */
        public static string Message(JObject auth, string code) =>
            (string)auth["errors"][code ?? ""] ?? (string.IsNullOrEmpty(code) ? "Unexpected error" : code);

        // ---- device accounts ----

        /** Adds an account to `accounts` and returns it. */
        public static JObject SignUp(JArray accounts, string email, string password, string name, long now)
        {
            Validate(email, password);
            if (accounts.Any(a => (string)a["email"] == email)) throw new AuthError("auth/email-already-in-use");
            var account = new JObject
            {
                ["uid"] = "local-" + now.ToString("x"),
                ["email"] = email,
                ["displayName"] = name,
                ["passwordHash"] = Hash(password),
            };
            accounts.Add(account);
            return account;
        }

        public static JObject SignIn(JArray accounts, string email, string password)
        {
            Validate(email, password);
            var hash = Hash(password);
            return accounts.OfType<JObject>().FirstOrDefault(a => (string)a["email"] == email && (string)a["passwordHash"] == hash)
                ?? throw new AuthError("auth/invalid-credential");
        }
    }
}
