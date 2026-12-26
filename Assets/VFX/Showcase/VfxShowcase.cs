using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FourPillars.Vfx
{
    /// <summary>Plays the ability effects one after another in a sandbox scene. Left and right choose one; space repeats it.</summary>
    public sealed class VfxShowcase : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public GameObject effect;
            public float targetDistance;
            public float viewDistance;
        }

        [SerializeField] private Transform target;
        [SerializeField] private Transform view;
        [SerializeField] private float pause = 0.5f;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        private GameObject current;
        private int index = -1;
        private float idle;
        private GUIStyle style;

        private void Start() => Play(0);

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.rightArrowKey.wasPressedThisFrame) { Play(index + 1); return; }
                if (keyboard.leftArrowKey.wasPressedThisFrame) { Play(index - 1); return; }
                if (keyboard.spaceKey.wasPressedThisFrame) { Play(index); return; }
            }

            // Every effect destroys itself, so a missing one means it ended.
            if (current != null) return;
            idle += Time.deltaTime;
            if (idle >= pause) Play(index + 1);
        }

        private void Play(int next)
        {
            if (entries.Length == 0) return;
            if (current != null) Destroy(current);
            index = (next + entries.Length) % entries.Length;
            idle = 0f;
            Entry entry = entries[index];
            Frame(index);
            current = Instantiate(entry.effect, transform.position, transform.rotation);
        }

        /// <summary>Places the target and the camera for that effect.</summary>
        public void Frame(int entry)
        {
            float distance = entries[entry].targetDistance;
            target.localPosition = new Vector3(0f, target.localPosition.y, distance);
            Vector3 middle = transform.TransformPoint(new Vector3(0f, 1.1f, distance * 0.5f));
            view.position = middle + new Vector3(0.75f, 0.42f, -0.5f).normalized * entries[entry].viewDistance;
            view.LookAt(middle);
        }

        private void OnGUI()
        {
            if (index < 0) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 24 };
            GUI.Label(new Rect(20f, 20f, 900f, 40f), $"{index + 1}/{entries.Length}  {entries[index].effect.name}", style);
            GUI.Label(new Rect(20f, 52f, 900f, 40f), "Flechas: anterior y siguiente. Espacio: repetir.", style);
        }
    }
}
