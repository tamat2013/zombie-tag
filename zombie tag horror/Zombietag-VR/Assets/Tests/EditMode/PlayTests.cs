using NUnit.Framework;
using UnityEngine;
using ZombieTag.Play;

namespace ZombieTag.Tests
{
    public sealed class PlayTests
    {
        const float Dt = 0.02f;

        static void Drag(MiniGame game, Vector2 from, Vector2 to)
        {
            game.Tick(false, from, Dt);
            for (int i = 0; i <= 10; i++) game.Tick(true, Vector2.Lerp(from, to, i / 10f), Dt);
            game.Tick(false, to, Dt);
        }

        static void Circle(MiniGame game, Vector2 center, Vector2 from, float degrees)
        {
            game.Tick(false, from, Dt);
            var steps = Mathf.CeilToInt(Mathf.Abs(degrees) / 10);
            for (int i = 0; i <= steps; i++)
                game.Tick(true, center + (Vector2)(Quaternion.Euler(0, 0, degrees * i / steps) * (from - center)), Dt);
        }

        [Test]
        public void WiresNeedTheMatchingSocket()
        {
            var game = new WiresGame(7);
            var wrong = 0;
            while (game.Socket(wrong) == game.Socket(0)) wrong++;
            Drag(game, game.Plug(0), game.Socket(wrong));
            Assert.AreEqual(0, game.Progress);
            for (int i = 0; i < 4; i++) Drag(game, game.Plug(i), game.Socket(i));
            Assert.IsTrue(game.Done);
        }

        [Test]
        public void ThePressThatOpenedThePanelGrabsNothing()
        {
            var game = new WiresGame(1);
            game.Tick(true, game.Plug(0), Dt);
            game.Tick(true, game.Socket(0), Dt);
            game.Tick(false, game.Socket(0), Dt);
            Assert.AreEqual(0, game.Progress);
        }

        [Test]
        public void CrankCountsClockwiseTurnsAndFasterWithTheUpgrade()
        {
            var slow = new CrankGame(1);
            Circle(slow, CrankGame.Center, slow.Handle, 1100);
            Assert.IsFalse(slow.Done, "counter-clockwise does nothing");
            var game = new CrankGame(1);
            Circle(game, CrankGame.Center, game.Handle, -900);
            Assert.IsFalse(game.Done);
            var fast = new CrankGame(1.25f);
            Circle(fast, CrankGame.Center, fast.Handle, -900);
            Assert.IsTrue(fast.Done);
        }

        [Test]
        public void DriveCopiesOnlyWhileHeldInThePort()
        {
            var game = new DriveGame(1);
            game.Tick(false, DriveGame.Start, Dt);
            game.Tick(true, DriveGame.Start, Dt);
            for (int i = 0; i < 150; i++) game.Tick(true, DriveGame.Port, Dt);
            var half = game.Progress;
            Assert.That(half, Is.EqualTo(0.5f).Within(0.05f));
            for (int i = 0; i < 100; i++) game.Tick(false, DriveGame.Port, Dt);
            Assert.AreEqual(half, game.Progress);
            game.Tick(true, DriveGame.Start, Dt);
            for (int i = 0; i < 160; i++) game.Tick(true, DriveGame.Port, Dt);
            Assert.IsTrue(game.Done);
        }

        [Test]
        public void TrashGoesIntoTheChute()
        {
            var game = new TrashGame(1);
            Drag(game, game.Bag(0), new Vector2(0.2f, 0.15f));
            Assert.AreEqual(0, game.Progress);
            for (int i = 0; i < game.Bags; i++) Drag(game, game.Bag(i), TrashGame.Chute);
            Assert.IsTrue(game.Done);
        }

        [Test]
        public void DialMustStayOnTheMark()
        {
            var game = new DialGame(1, 3);
            var from = DialGame.Center + new Vector2(0.06f, 0);
            Circle(game, DialGame.Center, from, -(game.Target - game.Value) / 0.18f);
            Assert.That(game.Value, Is.EqualTo(game.Target).Within(1.5f));
            Assert.IsFalse(game.Done);
            for (int i = 0; i < 70; i++) game.Tick(false, from, Dt);
            Assert.IsTrue(game.Done);
        }

        static bool Swing(Vector3 velocity, out Vector3 direction)
        {
            var detector = new ThrowDetector();
            for (int i = 0; i < 20; i++) detector.Add(i * Dt, velocity * (i * Dt));
            return detector.TryRelease(out direction);
        }

        [Test]
        public void OnlyARealSwingThrows()
        {
            Assert.IsTrue(Swing(new Vector3(0, 0.5f, 2.5f), out var direction));
            Assert.That(Vector3.Distance(direction, Vector3.forward), Is.LessThan(0.01f));
            Assert.IsFalse(Swing(new Vector3(0, 0, 0.4f), out _), "too slow");
            Assert.IsFalse(Swing(new Vector3(0, -3f, 0), out _), "dropped, not thrown");
        }
    }
}
