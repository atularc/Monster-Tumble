using UnityEditor.SceneManagement;
using UnityEngine;

namespace MonsterTower.EditorTools
{
    // In the editor, boards run in preview scenes, each with its own physics world, like the game's per-level worlds.
    public static class EditorWorld
    {
        static bool on;
        public static void Use()
        {
            if (on) return; on = true;
            Board.NewWorld = () => EditorSceneManager.NewPreviewScene();
            Board.CloseWorld = s => { if (s.IsValid()) EditorSceneManager.ClosePreviewScene(s); };
            var test = EditorSceneManager.NewPreviewScene();
            Debug.Log("[MT] preview scene has its own 2D physics: " + (test.GetPhysicsScene2D() != Physics2D.defaultPhysicsScene));
            EditorSceneManager.ClosePreviewScene(test);
        }
    }
}
