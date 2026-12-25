using System;
using System.Collections.Generic;

// A small deterministic Unity surface for logic tests. It is not a Unity engine
// or a game mod. Extend it only for APIs required by the behavioral tests.
namespace UnityEngine
{
    public enum KeyCode
    {
        None = 0,
        F8 = 287,
        F9 = 288,
        F10 = 289,
        F11 = 290
    }

    public enum PrimitiveType
    {
        Sphere,
        Cube
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 forward { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }

        public static Vector3 operator +(Vector3 left, Vector3 right)
        {
            return new Vector3(left.x + right.x, left.y + right.y, left.z + right.z);
        }

        public static Vector3 operator -(Vector3 left, Vector3 right)
        {
            return new Vector3(left.x - right.x, left.y - right.y, left.z - right.z);
        }

        public static Vector3 operator *(Vector3 value, float scale)
        {
            return new Vector3(value.x * scale, value.y * scale, value.z * scale);
        }

        public static Vector3 operator *(float scale, Vector3 value)
        {
            return value * scale;
        }

        public static bool operator ==(Vector3 left, Vector3 right)
        {
            return left.x == right.x && left.y == right.y && left.z == right.z;
        }

        public static bool operator !=(Vector3 left, Vector3 right)
        {
            return !(left == right);
        }

        public override bool Equals(object obj)
        {
            return obj is Vector3 && this == (Vector3)obj;
        }

        public override int GetHashCode()
        {
            return x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        }

        public override string ToString()
        {
            return "(" + x + ", " + y + ", " + z + ")";
        }
    }

    public struct Quaternion
    {
        public Vector3 EulerAngles;

        public static Quaternion identity
        {
            get { return Euler(0f, 0f, 0f); }
        }

        public static Quaternion Euler(float x, float y, float z)
        {
            Quaternion result;
            result.EulerAngles = new Vector3(x, y, z);
            return result;
        }

        public static Vector3 operator *(Quaternion rotation, Vector3 value)
        {
            // Enough yaw/pitch behavior for deterministic transform tests. The
            // production code never depends on quaternion math being exact here.
            float yaw = rotation.EulerAngles.y * Mathf.PI / 180f;
            float pitch = rotation.EulerAngles.x * Mathf.PI / 180f;
            float x = value.x * (float)Math.Cos(yaw) + value.z * (float)Math.Sin(yaw);
            float z = -value.x * (float)Math.Sin(yaw) + value.z * (float)Math.Cos(yaw);
            float y = value.y * (float)Math.Cos(pitch) - z * (float)Math.Sin(pitch);
            z = value.y * (float)Math.Sin(pitch) + z * (float)Math.Cos(pitch);
            return new Vector3(x, y, z);
        }
    }

    public struct Color
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public Color(float r, float g, float b, float a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public Color(float r, float g, float b)
            : this(r, g, b, 1f)
        {
        }

        public static Color HSVToRGB(float h, float s, float v)
        {
            h = h - (float)Math.Floor(h);
            float i = (float)Math.Floor(h * 6f);
            float f = h * 6f - i;
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);
            switch ((int)i % 6)
            {
                case 0: return new Color(v, t, p);
                case 1: return new Color(q, v, p);
                case 2: return new Color(p, v, t);
                case 3: return new Color(p, q, v);
                case 4: return new Color(t, p, v);
                default: return new Color(v, p, q);
            }
        }
    }

    public static class Mathf
    {
        public const float PI = 3.14159265358979323846f;

        public static float Sin(float value) { return (float)Math.Sin(value); }
        public static float Cos(float value) { return (float)Math.Cos(value); }

        public static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    public static class Time
    {
        public static float time;
        public static float deltaTime = 1f / 60f;
    }

    public static class Random
    {
        private static System.Random random = new System.Random(12345);

        public static void SetSeedForTests(int seed)
        {
            random = new System.Random(seed);
        }

        public static Vector3 insideUnitSphere
        {
            get
            {
                Vector3 value = new Vector3(
                    (float)(random.NextDouble() * 2.0 - 1.0),
                    (float)(random.NextDouble() * 2.0 - 1.0),
                    (float)(random.NextDouble() * 2.0 - 1.0));
                float length = (float)Math.Sqrt(value.x * value.x + value.y * value.y + value.z * value.z);
                if (length > 1f && length > 0f)
                {
                    value = value * (1f / length);
                }
                return value;
            }
        }

        public static float Range(float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        public static int Range(int min, int max)
        {
            return random.Next(min, max);
        }
    }

    public static class Input
    {
        private static readonly HashSet<KeyCode> down = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();

        public static bool GetKeyDown(KeyCode key) { return down.Contains(key); }
        public static bool GetKey(KeyCode key) { return held.Contains(key); }

        public static void SetKeyDownForTests(KeyCode key, bool value)
        {
            if (value) down.Add(key); else down.Remove(key);
        }

        public static void SetKeyHeldForTests(KeyCode key, bool value)
        {
            if (value) held.Add(key); else held.Remove(key);
        }

        public static void ClearForTests()
        {
            down.Clear();
            held.Clear();
        }
    }

    public class Object
    {
        private static readonly List<Object> instances = new List<Object>();

        public string name;
        public bool IsDestroyed { get; private set; }
        public bool IsPersistent { get; private set; }

        public Object()
        {
            instances.Add(this);
        }

        internal static List<Object> Instances
        {
            get { return instances; }
        }

        internal void MarkDestroyed()
        {
            IsDestroyed = true;
        }

        public static void Destroy(Object obj)
        {
            if (ReferenceEquals(obj, null) || obj.IsDestroyed)
            {
                return;
            }

            GameObject gameObject = obj as GameObject;
            if (gameObject != null)
            {
                gameObject.DestroyHierarchy();
            }
            obj.MarkDestroyed();
        }

        public static void DontDestroyOnLoad(Object obj)
        {
            if (!ReferenceEquals(obj, null))
            {
                obj.IsPersistent = true;
            }
        }

        public static T FindObjectOfType<T>() where T : Object
        {
            foreach (Object obj in instances)
            {
                if (!obj.IsDestroyed && obj is T)
                {
                    return (T)obj;
                }
            }
            return null;
        }

        internal static void ResetObjectsForTests()
        {
            instances.Clear();
        }

        public static bool operator ==(Object left, Object right)
        {
            bool leftNull = ReferenceEquals(left, null) || left.IsDestroyed;
            bool rightNull = ReferenceEquals(right, null) || right.IsDestroyed;
            if (leftNull || rightNull)
            {
                return leftNull && rightNull;
            }
            return ReferenceEquals(left, right);
        }

        public static bool operator !=(Object left, Object right)
        {
            return !(left == right);
        }

        public override bool Equals(object obj)
        {
            return this == obj as Object;
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform { get { return gameObject == null ? null : gameObject.transform; } }
    }

    public class Transform : Component
    {
        private readonly List<Transform> children = new List<Transform>();

        public Transform parent { get; private set; }
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }
        public Vector3 localPosition { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 forward { get { return rotation * Vector3.forward; } }
        public Vector3 up { get { return rotation * Vector3.up; } }
        public List<Transform> Children { get { return children; } }

        public Transform()
        {
            rotation = Quaternion.identity;
            localRotation = Quaternion.identity;
            localScale = Vector3.one;
        }

        internal Transform(GameObject owner) : this()
        {
            gameObject = owner;
        }

        public void SetParent(Transform newParent, bool worldPositionStays)
        {
            if (parent != null)
            {
                parent.children.Remove(this);
            }
            parent = newParent;
            if (parent != null && !parent.children.Contains(this))
            {
                parent.children.Add(this);
            }
        }

        public void Rotate(Vector3 euler)
        {
            Vector3 angles = rotation.EulerAngles + euler;
            rotation = Quaternion.Euler(angles.x, angles.y, angles.z);
        }
    }

    public class GameObject : Object
    {
        private readonly List<Component> components = new List<Component>();

        public Transform transform { get; private set; }
        public bool activeSelf { get; private set; }

        public GameObject(string name)
        {
            this.name = name;
            activeSelf = true;
            transform = new Transform(this);
            components.Add(transform);
        }

        public T AddComponent<T>() where T : Component, new()
        {
            T component = new T();
            component.gameObject = this;
            components.Add(component);
            return component;
        }

        public T GetComponent<T>() where T : class
        {
            foreach (Component component in components)
            {
                if (!component.IsDestroyed && component is T)
                {
                    return component as T;
                }
            }
            return null;
        }

        public void SetActive(bool value)
        {
            activeSelf = value;
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            GameObject result = new GameObject(type.ToString());
            MeshRenderer renderer = result.AddComponent<MeshRenderer>();
            renderer.material = new Material();
            result.AddComponent<Collider>();
            return result;
        }

        internal void DestroyHierarchy()
        {
            List<Transform> childCopy = new List<Transform>(transform.Children);
            foreach (Transform child in childCopy)
            {
                if (child.gameObject != null)
                {
                    Object.Destroy(child.gameObject);
                }
            }

            List<Component> componentCopy = new List<Component>(components);
            foreach (Component component in componentCopy)
            {
                component.MarkDestroyed();
            }
        }
    }

    public class Camera : Component
    {
        public static Camera main { get; set; }
    }

    public class Material : Object
    {
        public Color color { get; set; }
    }

    public class Renderer : Component
    {
        public Material material { get; set; }
    }

    public class MeshRenderer : Renderer
    {
    }

    public class Collider : Component
    {
        public bool enabled { get; set; }

        public Collider()
        {
            enabled = true;
        }
    }

    public class AudioClip : Object
    {
        public static bool ThrowOnCreateForTests;
        public static int CreateAttemptsForTests;

        public int samples;
        public int channels;
        public int frequency;
        public bool stream;
        public float[] Samples { get; private set; }

        public static AudioClip Create(string name, int samples, int channels, int frequency, bool stream)
        {
            CreateAttemptsForTests++;
            if (ThrowOnCreateForTests)
            {
                throw new InvalidOperationException("Simulated audio backend failure");
            }

            AudioClip clip = new AudioClip();
            clip.name = name;
            clip.samples = samples;
            clip.channels = channels;
            clip.frequency = frequency;
            clip.stream = stream;
            return clip;
        }

        public bool SetData(float[] data, int offsetSamples)
        {
            Samples = (float[])data.Clone();
            return true;
        }

        public static void ResetForTests()
        {
            ThrowOnCreateForTests = false;
            CreateAttemptsForTests = 0;
        }
    }

    public class AudioSource : Component
    {
        public bool playOnAwake { get; set; }
        public bool loop { get; set; }
        public float volume { get; set; }
        public AudioClip clip { get; set; }
        public int PlayOneShotCount { get; private set; }
        public AudioClip LastClip { get; private set; }

        public void PlayOneShot(AudioClip clip)
        {
            PlayOneShotCount++;
            LastClip = clip;
        }
    }

    public static class TestUnity
    {
        public static void Reset()
        {
            Camera.main = null;
            Object.ResetObjectsForTests();
            Time.time = 0f;
            Time.deltaTime = 1f / 60f;
            Random.SetSeedForTests(12345);
            AudioClip.ResetForTests();
            Input.ClearForTests();
        }

        public static List<Object> AllObjects()
        {
            return new List<Object>(Object.Instances);
        }

        public static GameObject CreateCamera(Vector3 position, Quaternion rotation)
        {
            GameObject cameraObject = new GameObject("TestCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.position = position;
            cameraObject.transform.rotation = rotation;
            Camera.main = camera;
            return cameraObject;
        }
    }
}
