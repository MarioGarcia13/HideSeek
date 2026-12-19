using Game.HideSeek.Net;
using NUnit.Framework;

namespace Game.HideSeek.Tests
{
    /// <summary>The join request carries the friend's name and the map they loaded, so the host can send them to its map.</summary>
    public sealed class JoinPayloadTests
    {
        [Test]
        public void NameAndMapSurviveTheTrip()
        {
            byte[] data = NetProtocol.PackJoin("Mario", "HideSeek_Arena");
            Assert.IsTrue(NetProtocol.TryUnpackJoin(data, out string name, out string map));
            Assert.AreEqual("Mario", name);
            Assert.AreEqual("HideSeek_Arena", map);
        }

        [Test]
        public void EmptyMapIsAllowed()
        {
            Assert.IsTrue(NetProtocol.TryUnpackJoin(NetProtocol.PackJoin("Sam", null), out string name, out string map));
            Assert.AreEqual("Sam", name);
            Assert.AreEqual(string.Empty, map);
        }

        [Test]
        public void OtherVersionsAndJunkAreRefused()
        {
            byte[] data = NetProtocol.PackJoin("Mario", "HideSeek_Arena");
            data[0] = (byte)(NetProtocol.Version - 1);
            Assert.IsFalse(NetProtocol.TryUnpackJoin(data, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(new byte[] { NetProtocol.Version }, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(new byte[] { NetProtocol.Version, 200, 1, 2 }, out _, out _));
            Assert.IsFalse(NetProtocol.TryUnpackJoin(null, out _, out _));
        }
    }
}
