using System.Text;
using Game.HideSeek.Net;
using NUnit.Framework;

namespace Game.HideSeek.Tests
{
    /// <summary>
    /// The join request carries the friend's game version, the map they loaded and their name. The host refuses any other
    /// version and says who has to update; it sends friends with the right version to its map.
    /// </summary>
    public sealed class JoinPayloadTests
    {
        private const string Friend = "You need to update the game", Host = "The host needs to update the game";

        private static byte[] Join(string version) => NetProtocol.PackJoin("Mario", "HideSeek_Arena", version);

        [Test]
        public void NameAndMapSurviveTheTrip()
        {
            Assert.IsTrue(NetProtocol.TryUnpackJoin(Join("0.2.0"), out string name, out string map));
            Assert.AreEqual("Mario", name);
            Assert.AreEqual("HideSeek_Arena", map);
        }

        [Test]
        public void EmptyMapIsAllowed()
        {
            Assert.IsTrue(NetProtocol.TryUnpackJoin(NetProtocol.PackJoin("Sam", null, "0.2.0"), out string name, out string map));
            Assert.AreEqual("Sam", name);
            Assert.AreEqual(string.Empty, map);
        }

        [Test]
        public void OtherLayoutsAndJunkAreRefused()
        {
            byte[] data = Join("0.2.0");
            data[0] = (byte)(NetProtocol.Version - 1);
            Assert.IsFalse(NetProtocol.TryUnpackJoin(data, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(new byte[] { NetProtocol.Version }, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(new byte[] { NetProtocol.Version, 0, 200, 1, 2 }, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(new byte[0], out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(null, out _, out _));
        }

        [Test]
        public void SameVersionMayJoin() => Assert.IsNull(NetProtocol.VersionProblem(Join("0.10.0"), "0.10.0"));

        // 0.9 is older than 0.10: versions are numbers, not text.
        [TestCase("0.1.0", "0.2.0", Friend)]
        [TestCase("0.9.0", "0.10.0", Friend)]
        [TestCase("0.10.0", "0.9.0", Host)]
        [TestCase("1.0.0", "0.10.0", Host)]
        public void WhoeverIsOlderIsToldToUpdate(string friend, string host, string expected)
        {
            string message = NetProtocol.VersionProblem(Join(friend), host);
            StringAssert.Contains(expected, message);
            StringAssert.Contains($"You have {friend}, the host has {host}.", message);
        }

        [Test]
        public void SameVersionWithAnotherLayoutIsRefused()
        {
            byte[] data = Join("0.2.0");
            data[0] = (byte)(NetProtocol.Version + 1);
            StringAssert.Contains(Host, NetProtocol.VersionProblem(data, "0.2.0"));
        }

        [Test]
        public void BuildsFromBeforeGameVersionsAreToldToUpdate()
        {
            // Layout 6, as released on 2026-12-24: [version][map length][map][name]
            byte[] old = Encoding.UTF8.GetBytes("\u0006\u000EHideSeek_ArenaMario");
            string message = NetProtocol.VersionProblem(old, "0.2.0");
            StringAssert.Contains(Friend, message);
            StringAssert.Contains("The host has version 0.2.0.", message);
            StringAssert.Contains(Friend, NetProtocol.VersionProblem(null, "0.2.0"));
        }

        [Test]
        public void UnreadableVersionIsRefused()
        {
            Assert.IsNotNull(NetProtocol.VersionProblem(new byte[] { NetProtocol.Version }, "0.2.0"));
            Assert.IsNotNull(NetProtocol.VersionProblem(Join("<b>junk"), "0.2.0"));
            Assert.IsNotNull(NetProtocol.VersionProblem(Join(null), "0.2.0"));
        }

        [Test]
        public void AnOldHostsAnswerNamesTheHost()
        {
            const string old = "Your game version is different from the host's. Get the host's latest build.";
            StringAssert.Contains(Host, NetProtocol.CorrectOldRefusal(old, "0.2.0"));
            Assert.AreEqual("The game is full.", NetProtocol.CorrectOldRefusal("The game is full.", "0.2.0"));
            Assert.IsNull(NetProtocol.CorrectOldRefusal(null, "0.2.0"));
        }
    }
}
