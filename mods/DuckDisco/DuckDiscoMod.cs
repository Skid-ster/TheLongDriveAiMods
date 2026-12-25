using System.Collections.Generic;
using TLDLoader;
using UnityEngine;

namespace DuckDisco
{
    // TLDLoader's SettingAPI handles rebindable settings in this version, while
    // Keybind remains its frame-input API. Keep the compatibility warning scoped
    // to this mod rather than hiding warnings from the rest of the project.
#pragma warning disable CS0618
    /// <summary>
    /// Duck Disco is a small, asset-free party mod. It follows the active camera,
    /// so it does not need to know anything about a particular map, save, or car.
    /// </summary>
    public sealed class DuckDiscoMod : Mod
    {
        private const int DuckCount = 8;
        private const int ConfettiPerBurst = 28;
        private const int MaxConfetti = 196;
        private const float ConfettiLifetime = 4.5f;
        private const int AudioSampleRate = 22050;
        private const float HornDuration = 0.7f;

        private readonly List<GameObject> ducks = new List<GameObject>();
        private readonly List<ConfettiPiece> confetti = new List<ConfettiPiece>();

        private GameObject duckRoot;
        private GameObject confettiRoot;
        private AudioSource audioSource;
        private AudioClip hornClip;
        private Keybind toggleKey;
        private Keybind honkKey;
        private SettingAPI settings;
        private bool partyActive;
        private bool audioInitializationFailed;

        public override string ID
        {
            get { return "M_DuckDisco"; }
        }

        public override string Name
        {
            get { return "Duck Disco"; }
        }

        public override string Author
        {
            get { return "TheLongDriveAiMods"; }
        }

        public override string Version
        {
            get { return "1.0.0"; }
        }

        // Opt in to updates in both the menu and a loaded game.
        public override bool LoadInMenu
        {
            get { return true; }
        }

        public override bool LoadInDB
        {
            get { return true; }
        }

        public override bool UseAssetsFolder
        {
            get { return false; }
        }

        // This mod uses the loader's Update/Keybind APIs and needs no Harmony patches.
        public override bool UseHarmony
        {
            get { return false; }
        }

        public override void OnLoad()
        {
            EnsureKeybinds();
            EnsureRoots();
        }

        // TLDLoader calls Config both during loading and when the mod settings
        // window is open. GUIKeyBinding persists rebinds and returns the active key.
        public override void Config()
        {
            EnsureKeybinds();

            if (settings == null)
            {
                settings = new SettingAPI(this);
            }

            toggleKey.Key = settings.GUIKeyBinding(
                toggleKey.Key, "Duck party", 20, 20);
            honkKey.Key = settings.GUIKeyBinding(
                honkKey.Key, "Honk and confetti", 20, 60);
        }

        public override void Update()
        {
            EnsureKeybinds();
            EnsureRoots();

            if (toggleKey != null && toggleKey.GetKeybindDown())
            {
                partyActive = !partyActive;

                if (partyActive)
                {
                    EnsureDucks();
                }

                if (duckRoot != null)
                {
                    duckRoot.SetActive(partyActive);
                }
            }

            if (honkKey != null && honkKey.GetKeybindDown())
            {
                PlayHonk();
                BurstConfetti();
            }

            if (partyActive)
            {
                Camera camera = GetCamera();

                if (camera == null)
                {
                    // A scene without a camera should not leave a stale party behind.
                    if (duckRoot != null)
                    {
                        duckRoot.SetActive(false);
                    }
                }
                else
                {
                    EnsureDucks();
                    duckRoot.SetActive(true);

                    // Put the ring four metres in front of the camera. Since the
                    // ring uses the camera rotation, it stays in view while driving.
                    duckRoot.transform.position =
                        camera.transform.position + camera.transform.forward * 4f;
                    duckRoot.transform.rotation = camera.transform.rotation;

                    UpdateDucks();
                }
            }

            // Confetti is world-space and continues even if the party is switched off.
            UpdateConfetti();
        }

        public override void OnUnload()
        {
            partyActive = false;
            audioInitializationFailed = false;

            if (duckRoot != null)
            {
                UnityEngine.Object.Destroy(duckRoot);
                duckRoot = null;
            }

            if (confettiRoot != null)
            {
                // This also destroys the confetti children.
                UnityEngine.Object.Destroy(confettiRoot);
                confettiRoot = null;
            }

            ducks.Clear();
            confetti.Clear();
            audioSource = null;

            if (hornClip != null)
            {
                UnityEngine.Object.Destroy(hornClip);
                hornClip = null;
            }
        }

        private void RegisterKeybind(Keybind keybind)
        {
            // A reload can create a new Mod instance while the loader's static
            // keybind lists still contain the previous instance's entries.
            Keybind.Keybinds.RemoveAll(existing => existing.ID == keybind.ID);
            Keybind.DefaultKeybinds.RemoveAll(existing => existing.ID == keybind.ID);
            Keybind.Add(this, keybind);
        }

        private void EnsureKeybinds()
        {
            if (toggleKey == null)
            {
                toggleKey = new Keybind(
                    "M_DuckDisco.Toggle",
                    "Duck Disco: toggle the duck party",
                    KeyCode.F8);
                RegisterKeybind(toggleKey);
            }

            if (honkKey == null)
            {
                honkKey = new Keybind(
                    "M_DuckDisco.Honk",
                    "Duck Disco: honk and throw confetti",
                    KeyCode.F9);
                RegisterKeybind(honkKey);
            }
        }

        private void EnsureRoots()
        {
            if (duckRoot == null)
            {
                duckRoot = new GameObject("DuckDisco_Ducks");
                UnityEngine.Object.DontDestroyOnLoad(duckRoot);
                duckRoot.SetActive(false);
            }

            if (confettiRoot == null)
            {
                confettiRoot = new GameObject("DuckDisco_Confetti");
                UnityEngine.Object.DontDestroyOnLoad(confettiRoot);
            }

            if (audioSource == null)
            {
                audioSource = confettiRoot.GetComponent<AudioSource>();

                if (audioSource == null)
                {
                    audioSource = confettiRoot.AddComponent<AudioSource>();
                }

                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.volume = 0.35f;
            }

            if (hornClip == null && !audioInitializationFailed)
            {
                try
                {
                    hornClip = CreateHornClip();
                }
                catch (System.Exception)
                {
                    // Audio is optional. The visual party still works if an audio
                    // backend is unavailable, without retrying every frame.
                    hornClip = null;
                    audioInitializationFailed = true;
                }
            }
        }

        private void EnsureDucks()
        {
            if (duckRoot == null || ducks.Count > 0)
            {
                return;
            }

            for (int i = 0; i < DuckCount; i++)
            {
                CreateDuck(i);
            }
        }

        private void CreateDuck(int index)
        {
            GameObject duck = new GameObject("DuckDisco_Duck_" + index);
            duck.transform.SetParent(duckRoot.transform, false);

            float hue = index / (float)DuckCount;
            Color bodyColor = Color.HSVToRGB(hue, 0.72f, 1f);
            Color headColor = Color.HSVToRGB((hue + 0.08f) % 1f, 0.48f, 1f);
            Color hatColor = Color.HSVToRGB((hue + 0.5f) % 1f, 0.82f, 1f);
            Color beakColor = new Color(1f, 0.45f, 0.05f, 1f);
            Color eyeColor = new Color(0.02f, 0.02f, 0.02f, 1f);

            // The duck faces local +Z. Its body, head, beak, eyes and party hat
            // are all made from Unity primitives, so there are no asset files.
            CreatePart(duck, PrimitiveType.Sphere, "Body", Vector3.zero,
                new Vector3(0.42f, 0.32f, 0.58f), bodyColor);
            CreatePart(duck, PrimitiveType.Sphere, "Head",
                new Vector3(0f, 0.30f, 0.28f), new Vector3(0.28f, 0.28f, 0.28f), headColor);
            CreatePart(duck, PrimitiveType.Cube, "Beak",
                new Vector3(0f, 0.29f, 0.57f), new Vector3(0.18f, 0.08f, 0.22f), beakColor);
            CreatePart(duck, PrimitiveType.Sphere, "Left eye",
                new Vector3(-0.11f, 0.39f, 0.49f), new Vector3(0.045f, 0.045f, 0.045f), eyeColor);
            CreatePart(duck, PrimitiveType.Sphere, "Right eye",
                new Vector3(0.11f, 0.39f, 0.49f), new Vector3(0.045f, 0.045f, 0.045f), eyeColor);
            CreatePart(duck, PrimitiveType.Cube, "Party hat",
                new Vector3(0f, 0.62f, 0.25f), new Vector3(0.24f, 0.18f, 0.24f), hatColor);

            ducks.Add(duck);
        }

        private static void CreatePart(
            GameObject parent,
            PrimitiveType primitiveType,
            string partName,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = partName;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = color;
            }

            // These are visual decorations, not new physics objects.
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                UnityEngine.Object.Destroy(collider);
            }
        }

        private void UpdateDucks()
        {
            float time = Time.time;

            for (int i = 0; i < ducks.Count; i++)
            {
                GameObject duck = ducks[i];
                if (duck == null)
                {
                    continue;
                }

                float angle = time * 1.25f + i * (2f * Mathf.PI / DuckCount);
                float radius = 1.65f + 0.15f * Mathf.Sin(time * 2f + i);
                float bob = Mathf.Sin(time * 4f + i) * 0.12f;

                duck.transform.localPosition = new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius * 0.55f + bob,
                    0f);
                duck.transform.localRotation = Quaternion.Euler(
                    0f,
                    180f + time * 90f + i * 37f,
                    Mathf.Sin(time * 3f + i) * 12f);

                float pulse = 1f + 0.08f * Mathf.Sin(time * 5f + i);
                duck.transform.localScale = Vector3.one * pulse;
            }
        }

        private static Camera GetCamera()
        {
            Camera camera = Camera.main;

            if (camera == null)
            {
                camera = UnityEngine.Object.FindObjectOfType<Camera>();
            }

            return camera;
        }

        private void PlayHonk()
        {
            if (audioSource != null && hornClip != null)
            {
                audioSource.PlayOneShot(hornClip);
            }
        }

        private void BurstConfetti()
        {
            EnsureRoots();

            Camera camera = GetCamera();
            if (camera == null)
            {
                return;
            }

            Vector3 origin = camera.transform.position + camera.transform.forward * 2.5f;

            for (int i = 0; i < ConfettiPerBurst; i++)
            {
                GameObject pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pieceObject.name = "DuckDisco_Confetti";
                pieceObject.transform.SetParent(confettiRoot.transform, false);
                pieceObject.transform.position = origin + UnityEngine.Random.insideUnitSphere * 0.45f;

                float size = UnityEngine.Random.Range(0.035f, 0.09f);
                pieceObject.transform.localScale = new Vector3(size, size * 0.35f, size * 1.8f);

                Renderer renderer = pieceObject.GetComponent<Renderer>();
                if (renderer != null)
                {
                    float hue = UnityEngine.Random.Range(0f, 1f);
                    renderer.material.color = Color.HSVToRGB(hue, 0.85f, 1f);
                }

                Collider collider = pieceObject.GetComponent<Collider>();
                if (collider != null)
                {
                    collider.enabled = false;
                    UnityEngine.Object.Destroy(collider);
                }

                Vector3 velocity = UnityEngine.Random.insideUnitSphere * 3.5f
                    + camera.transform.up * 2f;
                Vector3 spin = new Vector3(
                    UnityEngine.Random.Range(-240f, 240f),
                    UnityEngine.Random.Range(-240f, 240f),
                    UnityEngine.Random.Range(-240f, 240f));

                confetti.Add(new ConfettiPiece(pieceObject, velocity, spin));
            }

            // Bound the effect so repeated honks cannot grow without limit.
            while (confetti.Count > MaxConfetti)
            {
                ConfettiPiece oldest = confetti[0];
                if (oldest.GameObject != null)
                {
                    UnityEngine.Object.Destroy(oldest.GameObject);
                }

                confetti.RemoveAt(0);
            }
        }

        private void UpdateConfetti()
        {
            float deltaTime = Time.deltaTime;

            for (int i = confetti.Count - 1; i >= 0; i--)
            {
                ConfettiPiece piece = confetti[i];

                if (piece.GameObject == null)
                {
                    confetti.RemoveAt(i);
                    continue;
                }

                piece.Age += deltaTime;
                if (piece.Age >= ConfettiLifetime)
                {
                    UnityEngine.Object.Destroy(piece.GameObject);
                    confetti.RemoveAt(i);
                    continue;
                }

                piece.Velocity += new Vector3(0f, -5.5f, 0f) * deltaTime;
                piece.GameObject.transform.position += piece.Velocity * deltaTime;
                piece.GameObject.transform.Rotate(piece.Spin * deltaTime);
            }
        }

        private static AudioClip CreateHornClip()
        {
            int sampleCount = (int)(AudioSampleRate * HornDuration);
            float[] samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)AudioSampleRate;
                float frequency = 170f
                    + 55f * Mathf.Sin(t * 32f)
                    + 25f * Mathf.Sin(t * 7f);
                phase += 2f * Mathf.PI * frequency / AudioSampleRate;

                float attack = Mathf.Clamp01(t * 40f);
                float release = Mathf.Clamp01((HornDuration - t) * 8f);
                float envelope = attack * release;
                float wave = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f);
                samples[i] = wave * envelope * 0.45f;
            }

            AudioClip clip = AudioClip.Create(
                "DuckDisco_Horn",
                sampleCount,
                1,
                AudioSampleRate,
                false);
            clip.SetData(samples, 0);
            return clip;
        }

        private sealed class ConfettiPiece
        {
            public readonly GameObject GameObject;
            public readonly Vector3 Spin;
            public Vector3 Velocity;
            public float Age;

            public ConfettiPiece(GameObject gameObject, Vector3 velocity, Vector3 spin)
            {
                GameObject = gameObject;
                Velocity = velocity;
                Spin = spin;
                Age = 0f;
            }
        }
    }
}
#pragma warning restore CS0618
