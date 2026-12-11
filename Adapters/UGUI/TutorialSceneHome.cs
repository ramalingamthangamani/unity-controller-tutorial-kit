using UnityEngine;
using UnityEngine.SceneManagement;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// Puts an object the card made for itself into the CARD'S scene.
    ///
    /// <b>⚠ <c>new GameObject</c> AND <c>Instantiate</c> LAND IN THE ACTIVE SCENE, NOT THE
    /// CALLER'S.</b> The card's helpers (the controller models, their name tags, the display
    /// lamp) are root objects, because none of them can be a child of a canvas. A host that
    /// loads the card's scene additively and makes it active a frame later (every boot scene
    /// does) has the card drawing while the BOOT scene is still the active one. The helpers are
    /// then born in the boot scene and die with it when it is unloaded: no models, nothing
    /// logged, and the card still believes it is showing them. Played from the card's own scene
    /// in the editor there is only one scene to land in, so it is seen in a build and never
    /// before.
    /// </summary>
    internal static class TutorialSceneHome
    {
        /// <summary>Move the root object <paramref name="made"/> beside <paramref name="owner"/>.</summary>
        public static void Adopt(GameObject made, GameObject owner)
        {
            if (made == null || owner == null || !Application.isPlaying) return;
            if (made.transform.parent != null) return;

            Scene home = owner.scene;
            if (!home.IsValid() || made.scene == home) return;

            // An owner that persists has no scene to be moved into by handle; persisting the
            // helper is how it gets there.
            if (home.buildIndex == -1 && home.name == "DontDestroyOnLoad")
            {
                Object.DontDestroyOnLoad(made);
                return;
            }

            if (home.isLoaded) SceneManager.MoveGameObjectToScene(made, home);
        }
    }
}
