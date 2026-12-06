using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    [DefaultExecutionOrder(100)]
    internal sealed class WordboundNounSketch : MonoBehaviour
    {
        public Transform cameraView;
        public float roll;

        private void LateUpdate()
        {
            if (cameraView == null)
                return;
            transform.rotation = cameraView.rotation * Quaternion.Euler(0, 0, roll);
            transform.position = transform.parent.position - transform.up * (.5f * transform.lossyScale.y);
        }
    }

    public sealed partial class WordboundPrototype
    {
        private readonly Dictionary<string, Texture2D> nounSketches = new Dictionary<string, Texture2D>();

        private Texture2D NounSketch(string word)
        {
            if (nounSketches.TryGetValue(word, out var cached))
                return cached;
            string path;
            switch (bank.Group(word))
            {
                case "Animals": path = word == "wolf" ? "WordboundWolf" : "Animals/" + word; break;
                case "Plants and fungi": path = word == "grass" ? "Woodland/grass" : "Plants/" + word; break;
                default:
                    switch (word)
                    {
                        case "hive": case "spellbook": path = "Props/" + word; break;
                        case "sword": path = "Nouns/blade"; break;
                        case "boulder": case "bridge": case "cabin": case "log": case "stepping-stone":
                            path = "Woodland/" + word;
                            break;
                        default: path = "Nouns/" + word; break;
                    }
                    break;
            }
            var texture = Resources.Load<Texture2D>(path);
            nounSketches.Add(word, texture);
            return texture;
        }

        private Transform CreateNounSketch(string word, Texture2D texture, Vector3 point, float size, Color tint)
        {
            var root = new GameObject(WordBank.Display(word)).transform;
            root.SetParent(world, false);
            root.position = point;
            Quaternion rotation = view.transform.rotation;
            var art = DrawSketch("Noun illustration", texture, point, size, size, false, rotation, tint);
            art.SetParent(root, true);
            art.localPosition = rotation * Vector3.down * (art.localScale.y * .5f);
            art.gameObject.AddComponent<WordboundNounSketch>().cameraView = view.transform;
            return root;
        }
    }
}
