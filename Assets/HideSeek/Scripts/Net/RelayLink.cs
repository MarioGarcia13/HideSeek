using System;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Game.HideSeek.Net
{
    /// <summary>Unity Relay: gives the host a join code and connects friends to it, with no router setup.</summary>
    internal static class RelayLink
    {
        public static async Task<(RelayServerData server, string code)> Host(int connections)
        {
            await SignIn();
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(connections);
            string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            return (allocation.ToRelayServerData("dtls"), code);
        }

        public static async Task<RelayServerData> Join(string code)
        {
            await SignIn();
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);
            return allocation.ToRelayServerData("dtls");
        }

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // Two copies on one PC need separate identities: start the second with  -profile two
                string profile = CommandLineValue("-profile");
                if (profile != null) options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public static string Explain(Exception e)
        {
            if (e is RelayServiceException relay)
            {
                switch (relay.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.InvalidRequest:
                        return "No lobby found with that code. Check it, and that the host is still there.";
                    case RelayExceptionReason.NetworkError:
                        return "Could not reach Unity's online service. Check the internet connection.";
                }
            }
            Debug.LogException(e);
            return "Online service error: " + e.Message;
        }

        private static string CommandLineValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
