using System.Collections.Generic;
using Game.HideSeek.Core;
using Game.HideSeek.Net;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;

namespace Game.HideSeek.Tests
{
    /// <summary>The lobby's rules: when the countdown starts, what stops it, what is locked, and what friends receive.</summary>
    public sealed class LobbyStateTests
    {
        private const string Map = "HideSeek_Arena";

        private static LobbyState TwoPlayers()
        {
            var lobby = new LobbyState(new MatchSettingsData(), "ABC123");
            lobby.Add(0, "Mario");
            lobby.Add(1, "Sam");
            return lobby;
        }

        private static LobbyState CountingDown()
        {
            var lobby = TwoPlayers();
            lobby.SetMap(Map);
            lobby.SetReady(0, true);
            lobby.SetReady(1, true);
            return lobby;
        }

        [Test]
        public void CountdownNeedsEveryoneReadyAndAMap()
        {
            var lobby = TwoPlayers();
            lobby.SetReady(0, true);
            Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase);
            lobby.SetReady(1, true);
            Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase, "no map yet");
            lobby.SetMap(Map);
            Assert.AreEqual(LobbyPhase.Countdown, lobby.Phase);
            Assert.AreEqual(5f, lobby.CountdownLeft);
        }

        [Test]
        public void MatchBeginsOnceAfterFiveSeconds()
        {
            var lobby = CountingDown();
            Assert.IsFalse(lobby.Tick(4.9f));
            Assert.IsTrue(lobby.Tick(0.2f));
            Assert.AreEqual(LobbyPhase.Match, lobby.Phase);
            Assert.AreEqual(1, lobby.MatchNumber);
            Assert.IsFalse(lobby.Tick(10f));
        }

        [Test]
        public void AnyoneCanCancelAndTheCountdownStartsOver()
        {
            foreach (ulong who in new ulong[] { 0, 1 })
            {
                var lobby = CountingDown();
                lobby.Tick(3f);
                lobby.SetReady(who, false);
                Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase);
                Assert.IsFalse(lobby.Tick(10f));
                lobby.SetReady(who, true);
                Assert.AreEqual(5f, lobby.CountdownLeft);
            }
        }

        [Test]
        public void NewcomerStopsTheCountdown()
        {
            var lobby = CountingDown();
            lobby.Add(2, "Alex");
            Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase);
        }

        [Test]
        public void CountdownStartsWhenTheLastUnreadyPlayerLeaves()
        {
            var lobby = CountingDown();
            lobby.Add(2, "Alex");
            lobby.Remove(2);
            Assert.AreEqual(LobbyPhase.Countdown, lobby.Phase);
        }

        [Test]
        public void AloneNeedsBots()
        {
            var lobby = new LobbyState(new MatchSettingsData { Bots = false }, null);
            lobby.Add(0, "Mario");
            lobby.SetMap(Map);
            lobby.SetReady(0, true);
            Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase);
            lobby.SetSettings(new MatchSettingsData { Bots = true });
            Assert.AreEqual(LobbyPhase.Countdown, lobby.Phase);
        }

        [Test]
        public void MapAndSettingsAreLockedDuringTheCountdown()
        {
            var lobby = CountingDown();
            Assert.IsFalse(lobby.SetMap("Other"));
            Assert.IsFalse(lobby.SetSettings(new MatchSettingsData { HideSeconds = 30f }));
            Assert.AreEqual(Map, lobby.Map);
            Assert.AreEqual(300f, lobby.Settings.HideSeconds);
        }

        [Test]
        public void BackToTheLobbyKeepsMapAndClearsReady()
        {
            var lobby = CountingDown();
            lobby.Tick(5f);
            lobby.ReturnToLobby();
            Assert.AreEqual(LobbyPhase.Waiting, lobby.Phase);
            Assert.AreEqual(Map, lobby.Map);
            foreach (var player in lobby.Players) Assert.IsFalse(player.Ready);
        }

        [Test]
        public void SameNamesAreToldApart()
        {
            var lobby = TwoPlayers();
            lobby.Add(2, "mario");
            lobby.Add(3, "Mario");
            Assert.AreEqual("mario (2)", lobby.Players[2].Name);
            Assert.AreEqual("Mario (3)", lobby.Players[3].Name);
        }

        [Test]
        public void FriendsReceiveTheWholeLobby()
        {
            var sent = CountingDown();
            sent.Tick(1.5f);
            var received = new LobbyState();
            using (var writer = new FastBufferWriter(1024, Allocator.Temp))
            {
                NetProtocol.WriteLobby(writer, sent);
                using var reader = new FastBufferReader(writer, Allocator.Temp);
                NetProtocol.ReadLobby(reader, received, new List<LobbyPlayer>());
            }
            Assert.AreEqual(LobbyPhase.Countdown, received.Phase);
            Assert.AreEqual(3.5f, received.CountdownLeft, 0.001f);
            Assert.AreEqual(Map, received.Map);
            Assert.AreEqual("ABC123", received.JoinCode);
            Assert.AreEqual(2, received.Players.Count);
            Assert.AreEqual("Sam", received.Find(1).Name);
            Assert.IsTrue(received.Find(1).Ready);
        }

        [Test]
        public void EveryRuleReachesFriendsAndTheMatch()
        {
            var settings = new MatchSettingsData();
            foreach (var rule in MatchRule.All) rule.Step(settings, rule.CanStep(settings, 1) ? 1 : -1);
            var received = new LobbyState();
            using (var writer = new FastBufferWriter(1024, Allocator.Temp))
            {
                NetProtocol.WriteLobby(writer, new LobbyState(settings, null));
                using var reader = new FastBufferReader(writer, Allocator.Temp);
                NetProtocol.ReadLobby(reader, received, new List<LobbyPlayer>());
            }
            var defaults = new MatchSettingsData();
            var config = new HideSeekConfig();
            settings.ApplyTo(config);
            var inMatch = MatchSettingsData.From(config);
            inMatch.Bots = settings.Bots;               // not part of the config
            foreach (var rule in MatchRule.All)
            {
                Assert.AreNotEqual(rule.Show(defaults), rule.Show(settings), rule.Label);
                Assert.AreEqual(rule.Show(settings), rule.Show(received.Settings), rule.Label);
                Assert.AreEqual(rule.Show(settings), rule.Show(inMatch), rule.Label);
            }
        }

        [Test]
        public void EveryOptionIsAllowedByTheConfig()
        {
            foreach (var rule in MatchRule.All)
            {
                var settings = new MatchSettingsData();
                while (rule.CanStep(settings, -1)) rule.Step(settings, -1);
                while (true)
                {
                    var config = new HideSeekConfig();
                    settings.ApplyTo(config);
                    var after = MatchSettingsData.From(config);
                    after.Bots = settings.Bots;
                    Assert.AreEqual(rule.Show(settings), rule.Show(after), rule.Label);
                    if (!rule.CanStep(settings, 1)) break;
                    rule.Step(settings, 1);
                }
            }
        }
    }
}
