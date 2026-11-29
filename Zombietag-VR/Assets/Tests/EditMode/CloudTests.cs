// Accounts and the shape of the profile on the server: the pure parts, and (when a Firebase emulator is given with
// -zt-firebase <config file>) the whole way from sign up to the saved profile, under the repository's own rules.
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieTag.Logic;
using ZombieTag.Services;

namespace ZombieTag.Tests
{
    public class CloudTests
    {
        // The answers of hash() in src/services/authService.ts.
        [TestCase("", "41c6ce57deadbeef")]
        [TestCase("123456", "601078f03b436428")]
        [TestCase("secret-pass", "c1650401176241b5")]
        [TestCase("סיסמה123", "90d360c029cedc1c")]
        [TestCase("a😀b", "39d15d0deb842401")]
        public void LocalPasswordsHashLikeTheRegularGame(string password, string hash) => Assert.AreEqual(hash, Accounts.Hash(password));

        [Test]
        public void DeviceAccountsSignUpAndIn()
        {
            var accounts = new JArray();
            var email = Accounts.Clean("  Dana@Example.COM ");
            var made = Accounts.SignUp(accounts, email, "123456", "Dana", 1000);
            Assert.AreEqual("local-3e8", (string)made["uid"]);
            Assert.AreEqual("Dana", (string)Accounts.SignIn(accounts, "dana@example.com", "123456")["displayName"]);
            Assert.AreEqual("auth/email-already-in-use", Code(() => Accounts.SignUp(accounts, email, "123456", "Other", 2000)));
            Assert.AreEqual("auth/invalid-credential", Code(() => Accounts.SignIn(accounts, email, "654321")));
            Assert.AreEqual("auth/invalid-email", Code(() => Accounts.SignIn(accounts, "dana", "123456")));
            Assert.AreEqual("auth/weak-password", Code(() => Accounts.SignUp(accounts, "new@example.com", "123", "New", 3000)));
            Assert.AreEqual("auth/missing-email", Code(() => Accounts.ValidateReset("")));
        }

        static string Code(Action what) => Assert.Throws<AuthError>(() => what()).Code;

        [Test]
        public void ServerErrorsHaveTheGameTexts()
        {
            var auth = JObject.Parse(Settings.Data.Auth.ToString());
            Assert.AreEqual("auth/weak-password", Accounts.FromFirebase("WEAK_PASSWORD : Password should be at least 6 characters"));
            Assert.AreEqual("Wrong email or password", Accounts.Message(auth, Accounts.FromFirebase("INVALID_LOGIN_CREDENTIALS")));
            Assert.AreEqual("No network connection", Accounts.Message(auth, "auth/network-request-failed"));
            Assert.AreEqual("SOMETHING_NEW", Accounts.Message(auth, Accounts.FromFirebase("SOMETHING_NEW")));
        }

        [Test]
        public void ProfilesSurviveTheTripThroughFirestore()
        {
            var profile = JObject.Parse(@"{""uid"":""u1"",""coins"":2500,""xp"":12.0,""ratio"":0.5,""dayKey"":""2026-11-29"",
                ""owned"":[""a"",""b""],""none"":null,""on"":true,""empty"":[],""stats"":{""wins"":3},""odd key"":{}}");
            var document = CloudData.Document(profile);
            Assert.AreEqual("12", (string)document["fields"]["xp"]["integerValue"]);
            Assert.AreEqual(0.5, (double)document["fields"]["ratio"]["doubleValue"]);
            var back = CloudData.Read(document);
            Assert.IsTrue(JToken.DeepEquals(back, JObject.Parse(profile.ToString().Replace("12.0", "12"))), back.ToString());
            var mask = CloudData.Mask(profile);
            StringAssert.Contains("updateMask.fieldPaths=coins&", mask);
            StringAssert.EndsWith("updateMask.fieldPaths=%60odd%20key%60", mask);
        }

        [Test]
        public void TheLeaderboardRowHasOnlyThePublicFields()
        {
            var row = CloudData.BoardEntry(JObject.Parse(@"{""uid"":""u1"",""displayName"":""   "",""xp"":10.7,""email"":""x@y.zz"",
                ""stats"":{""wins"":-1,""infections"":4,""tasksCompleted"":9}}"), 30);
            CollectionAssert.AreEqual(new[] { "uid", "name", "xp", "wins", "infections", "tasks" }, row.Properties().Select(p => p.Name));
            Assert.AreEqual("Player", (string)row["name"]);
            Assert.AreEqual(10, (long)row["xp"]);
            Assert.AreEqual(0, (long)row["wins"]);
            Assert.AreEqual(9, (long)row["tasks"]);
        }

        /** Needs `firebase emulators:start --only auth,firestore` and -zt-firebase with its address. */
        [UnityTest]
        public IEnumerator AccountsAndProfilesWorkAgainstTheEmulator()
        {
            if (!Environment.GetCommandLineArgs().Contains("-zt-firebase")) Assert.Ignore("No Firebase emulator given");
            var keys = new[] { "zt.session", "zt.profile", "zt.accounts" };
            var before = keys.Select(k => PlayerPrefs.GetString(k, "")).ToArray();
            var run = Journey();
            while (!run.IsCompleted) yield return null;
            Account.SignOut();
            for (var i = 0; i < keys.Length; i++)
                if (before[i].Length > 0) PlayerPrefs.SetString(keys[i], before[i]);
                else PlayerPrefs.DeleteKey(keys[i]);
            if (run.IsFaulted) throw run.Exception.InnerException;
        }

        static async Task Journey()
        {
            await Cloud.Load();
            Assert.IsTrue(Cloud.Configured, "The emulator config was not read");
            var email = $"vr{DateTime.UtcNow.Ticks}@example.com";

            // A new player: the profile and the leaderboard row are made.
            var user = await Account.SignUp(email, "secret-pass", "Dana");
            var path = "users/" + user.Uid;
            await ProfileStore.Load();
            var saved = await Document(path);
            Assert.AreEqual("Dana", (string)saved["displayName"]);
            Assert.AreEqual(email, (string)saved["email"]);
            Assert.Greater((long)saved["createdAt"], 0);
            Assert.AreEqual("Dana", (string)(await Document("leaderboard/" + user.Uid))["name"]);

            // The phone adds a field this version does not know; a save from VR keeps it.
            var phone = new JObject { ["phoneOnly"] = "keep me" };
            var wrote = await Cloud.PatchDocument(path, CloudData.Document(phone), CloudData.Mask(phone), await Account.Token());
            Assert.IsTrue(wrote.Ok, wrote.Error);
            var next = (JObject)ProfileStore.Current.DeepClone();
            next["coins"] = 777;
            ProfileStore.Save(next);
            for (var i = 0; i < 100 && (long)(saved = await Document(path))["coins"] != 777; i++) await Task.Delay(100);
            Assert.AreEqual(777, (long)saved["coins"]);
            Assert.AreEqual("keep me", (string)saved["phoneOnly"]);

            // Another device: nothing saved here, everything comes from the server.
            var key = ProfileStore.Key;
            Account.SignOut();
            PlayerPrefs.DeleteKey(key);
            Assert.AreEqual("auth/invalid-credential", await Refused(() => Account.SignIn(email, "wrong-pass")));
            Assert.AreEqual("auth/email-already-in-use", await Refused(() => Account.SignUp(email, "secret-pass", "Twin")));
            await Account.SignIn(email, "secret-pass");
            await ProfileStore.Load();
            Assert.AreEqual(777, (long)ProfileStore.Current["coins"]);
            Assert.AreEqual("keep me", (string)ProfileStore.Current["phoneOnly"]);
            Assert.AreEqual(email, await Account.ResetPassword(email));
            Account.SignOut();
            PlayerPrefs.DeleteKey(key);

            // The leaderboard queries: the best rows first, and a count of those ahead.
            var again = await Account.SignIn(email, "secret-pass");
            var rows = await Cloud.Top("leaderboard", "xp", 50, await Account.Token());
            Assert.IsNotNull(rows, "The query was refused");
            Assert.IsTrue(rows.Exists(r => (string)r["uid"] == again.Uid), "This player is not on the board");
            Assert.GreaterOrEqual(await Cloud.CountAbove("leaderboard", "xp", -1, await Account.Token()), 1);

            // A tournament entry: registering creates it, and points are only ever added.
            var tournament = "tournaments/vr-" + DateTime.UtcNow.Ticks;
            var entry = new JObject { ["uid"] = again.Uid, ["name"] = "Dana" };
            foreach (var points in new[] { 0, 100, 0, 15 })
            {
                var added = await Cloud.Increment($"{tournament}/entries/{again.Uid}", entry, "points", points, await Account.Token());
                Assert.IsTrue(added.Ok, added.Error);
            }
            var standings = await Cloud.Top("entries", "points", 50, await Account.Token(), tournament);
            Assert.IsNotNull(standings, "The tournament query was refused");
            Assert.AreEqual(1, standings.Count);
            Assert.AreEqual(115, (long)standings[0]["points"]);
            Assert.AreEqual("Dana", (string)standings[0]["name"]);
            Account.SignOut();
            PlayerPrefs.DeleteKey(key);

            var guest = await Account.SignInGuest();
            Assert.IsTrue(guest.IsCloud);
            await ProfileStore.Load();
            Assert.AreEqual("Guest", (string)(await Document("users/" + guest.Uid))["displayName"]);
            PlayerPrefs.DeleteKey(ProfileStore.Key);
        }

        static async Task<JObject> Document(string path)
        {
            var reply = await Cloud.GetDocument(path, await Account.Token());
            for (var i = 0; i < 100 && reply.Status == 404; i++)
            {
                await Task.Delay(100);
                reply = await Cloud.GetDocument(path, await Account.Token());
            }
            Assert.IsTrue(reply.Ok, path + ": " + reply.Error);
            return CloudData.Read(reply.Body);
        }

        static async Task<string> Refused(Func<Task> what)
        {
            try
            {
                await what();
            }
            catch (AuthError e)
            {
                return e.Code;
            }
            return null;
        }
    }
}
