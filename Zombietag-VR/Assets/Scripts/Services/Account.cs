// Email + password accounts and guests, as src/services/authService.ts: Firebase Auth when the project is configured,
// otherwise accounts kept on this device. The signed in player stays signed in until they sign out.
using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public sealed class User
    {
        public string Uid, Email, Name;
        /** Null for an account kept on this device only. */
        public string RefreshToken;
        public bool IsCloud => !string.IsNullOrEmpty(RefreshToken);
    }

    public static class Account
    {
        const string SessionKey = "zt.session", AccountsKey = "zt.accounts";

        static bool read;
        static User user;
        static string idToken;
        static float expires;

        /** The signed in player, or null. */
        public static User Current
        {
            get
            {
                if (!read) Read();
                return user;
            }
        }

        public static string LocalGuestUid => (string)Settings.Data.Auth["localGuestUid"];

        public static bool Online => Cloud.Configured;

        /** Call once Cloud.Load has finished: drops a saved session that does not fit how the game runs now. */
        public static async Task Restore()
        {
            await Cloud.Load();
            var saved = Current;
            if (saved == null) return;
            // Online, a Firebase user or the device guest may stay; offline, only accounts of this device.
            var fits = Cloud.Configured ? saved.IsCloud || saved.Uid == LocalGuestUid : !saved.IsCloud;
            if (fits) return;
            user = null;
            ProfileStore.Reload();
        }

        static void Read()
        {
            read = true;
            var text = PlayerPrefs.GetString(SessionKey, "");
            if (text.Length == 0) return;
            try
            {
                user = JsonConvert.DeserializeObject<User>(text);
            }
            catch (JsonException e)
            {
                Debug.LogError("[Account] The saved session cannot be read: " + e.Message);
            }
        }

        static User Remember(User next)
        {
            read = true;
            user = next;
            if (next == null) PlayerPrefs.DeleteKey(SessionKey);
            else PlayerPrefs.SetString(SessionKey, JsonConvert.SerializeObject(next));
            PlayerPrefs.Save();
            ProfileStore.Reload();
            return next;
        }

        public static async Task<User> SignUp(string email, string password, string displayName)
        {
            await Cloud.Load();
            email = Accounts.Clean(email);
            Accounts.Validate(email, password);
            var name = string.IsNullOrWhiteSpace(displayName) ? Accounts.NameFrom(email) : displayName.Trim();
            if (!Cloud.Configured)
            {
                var accounts = LocalAccounts();
                var made = Accounts.SignUp(accounts, email, password, name, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                SaveAccounts(accounts);
                return Remember(new User { Uid = (string)made["uid"], Email = email, Name = name });
            }
            var reply = Check(await Cloud.Auth("accounts:signUp",
                new JObject { ["email"] = email, ["password"] = password, ["returnSecureToken"] = true }));
            var created = Signed(reply, email, name);
            // The name belongs to the Firebase user too; the profile gets it either way.
            await Cloud.Auth("accounts:update", new JObject { ["idToken"] = idToken, ["displayName"] = name, ["returnSecureToken"] = false });
            return Remember(created);
        }

        public static async Task<User> SignIn(string email, string password)
        {
            await Cloud.Load();
            email = Accounts.Clean(email);
            Accounts.Validate(email, password);
            if (!Cloud.Configured)
            {
                var found = Accounts.SignIn(LocalAccounts(), email, password);
                return Remember(new User { Uid = (string)found["uid"], Email = email, Name = (string)found["displayName"] });
            }
            var reply = Check(await Cloud.Auth("accounts:signInWithPassword",
                new JObject { ["email"] = email, ["password"] = password, ["returnSecureToken"] = true }));
            var name = (string)reply["displayName"];
            return Remember(Signed(reply, email, string.IsNullOrEmpty(name) ? Accounts.NameFrom(email) : name));
        }

        /** Emails a password reset link (Firebase only). Returns the address it was sent to. */
        public static async Task<string> ResetPassword(string email)
        {
            await Cloud.Load();
            email = Accounts.Clean(email);
            Accounts.ValidateReset(email);
            if (!Cloud.Configured) throw new AuthError("auth/offline-reset");
            Check(await Cloud.Auth("accounts:sendOobCode", new JObject { ["requestType"] = "PASSWORD_RESET", ["email"] = email }));
            return email;
        }

        /** An anonymous Firebase user, or the guest of this device when that is not possible. */
        public static async Task<User> SignInGuest()
        {
            await Cloud.Load();
            const string name = "Guest";
            if (Cloud.Configured)
            {
                var reply = await Cloud.Auth("accounts:signUp", new JObject { ["returnSecureToken"] = true });
                if (reply.Ok) return Remember(Signed(reply.Body, "", name));
                Debug.LogWarning("[Account] Anonymous sign-in failed, using a local guest: " + reply.Error);
            }
            var guest = LocalAccounts().FirstOrDefault(a => (string)a["uid"] == LocalGuestUid);
            return Remember(new User { Uid = LocalGuestUid, Email = "", Name = (string)guest?["displayName"] ?? name });
        }

        public static void SignOut()
        {
            idToken = null;
            Remember(null);
        }

        /** A fresh enough token for the signed in Firebase user, or null. A session the server ended is signed out. */
        public static async Task<string> Token()
        {
            var owner = Current;
            if (owner == null || !owner.IsCloud || !Cloud.Configured) return null;
            if (idToken != null && Time.realtimeSinceStartup < expires) return idToken;
            var reply = await Cloud.Refresh(owner.RefreshToken);
            if (user != owner) return null; // signed out or switched while waiting
            if (reply.Ok)
            {
                owner.RefreshToken = (string)reply.Body["refresh_token"];
                Keep((string)reply.Body["id_token"], (string)reply.Body["expires_in"]);
                PlayerPrefs.SetString(SessionKey, JsonConvert.SerializeObject(owner));
                PlayerPrefs.Save();
                return idToken;
            }
            // The account is gone or its password changed: sign in again. Without a network the session is kept.
            var why = reply.Error.Split(' ')[0];
            if (why is "TOKEN_EXPIRED" or "USER_DISABLED" or "USER_NOT_FOUND" or "INVALID_REFRESH_TOKEN")
            {
                Debug.LogWarning("[Account] The session is no longer valid: " + why);
                SignOut();
            }
            return null;
        }

        static User Signed(JObject reply, string email, string name)
        {
            Keep((string)reply["idToken"], (string)reply["expiresIn"]);
            return new User { Uid = (string)reply["localId"], Email = email, Name = name, RefreshToken = (string)reply["refreshToken"] };
        }

        static void Keep(string token, string seconds)
        {
            idToken = token;
            expires = Time.realtimeSinceStartup + (int.TryParse(seconds, out var s) ? s : 3600) - 60;
        }

        static JObject Check(Cloud.Reply reply) => reply.Ok ? reply.Body : throw new AuthError(Accounts.FromFirebase(reply.Error));

        static JArray LocalAccounts()
        {
            var text = PlayerPrefs.GetString(AccountsKey, "");
            return text.Length > 0 ? JArray.Parse(text) : new JArray();
        }

        static void SaveAccounts(JArray accounts)
        {
            PlayerPrefs.SetString(AccountsKey, accounts.ToString(Formatting.None));
            PlayerPrefs.Save();
        }
    }
}
