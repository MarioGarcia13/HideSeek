using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.HideSeek.Tests
{
    /// <summary>
    /// Every bot and friend body in the real maps disappears when caught and comes back for the next round. The bodies
    /// once kept a saved list of what to hide, which went empty when the models were renamed.
    /// </summary>
    public class CaughtBodyTests
    {
        [TestCase("HideSeek_MedicalPlaza")]
        [TestCase("HideSeek_SpiralPark")]
        [TestCase("HideSeek_Arena")]
        public void EveryBodyDisappearsWhenCaughtAndComesBack(string map)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/HideSeek/Scenes/{map}.unity");
            try
            {
                int bodies = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var actor in root.GetComponentsInChildren<HideSeekActor>(true))
                    {
                        if (actor.GetComponent<HumanActorControl>() != null) continue;     // the local player: FirstPersonView
                        var control = actor.GetComponent<IActorControl>();
                        actor.gameObject.SetActive(true);
                        Assert.IsNotEmpty(Drawn(actor), $"{actor.name} has no body");
                        control.SetCaught(true);
                        Assert.IsEmpty(Drawn(actor), $"{actor.name} is still visible after being caught");
                        control.SetCaught(false);
                        Assert.IsNotEmpty(Drawn(actor), $"{actor.name} did not come back");
                        bodies++;
                    }
                Assert.Greater(bodies, 0);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static List<string> Drawn(HideSeekActor actor)
        {
            var drawn = new List<string>();
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy) drawn.Add(renderer.name);
            return drawn;
        }
    }
}
