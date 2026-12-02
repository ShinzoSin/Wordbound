using UnityEditor;
using UnityEngine;

namespace Wordbound
{
    public static class WordboundSceneMenu
    {
        [MenuItem("GameObject/Wordbound/Add Prototype", false, 10)]
        private static void AddPrototype()
        {
            var root = Object.FindObjectOfType<WordboundPrototype>();
            if (root != null)
            {
                Selection.activeGameObject = root.gameObject;
                return;
            }

            var gameObject = new GameObject("Wordbound Prototype");
            Undo.RegisterCreatedObjectUndo(gameObject, "Add Wordbound Prototype");
            Undo.AddComponent<WordboundPrototype>(gameObject);
            Selection.activeGameObject = gameObject;
        }
    }
}
