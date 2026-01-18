using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed class Box2DUnityBridge : MonoBehaviour
{
    private const string DllName = "box2d_unity";

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_Vec2
    {
        public float x;
        public float y;
    }

    public enum B2U_BodyType : int
    {
        Static = 0,
        Kinematic = 1,
        Dynamic = 2
    }

    public enum B2U_ContactEventType : int
    {
        Begin = 0,
        End = 1,
        Hit = 2
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_BodyDef
    {
        public int type;
        public B2U_Vec2 position;
        public float angle;
        public B2U_Vec2 linearVelocity;
        public float angularVelocity;
        public float gravityScale;
        public float linearDamping;
        public float angularDamping;
        public byte allowSleep;
        public byte fixedRotation;
        public byte isBullet;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_BoxBodyDef
    {
        public B2U_BodyDef body;
        public float hx;
        public float hy;
        public float density;
        public float friction;
        public float restitution;
        public int layer;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_CircleBodyDef
    {
        public B2U_BodyDef body;
        public float cx;
        public float cy;
        public float radius;
        public float density;
        public float friction;
        public float restitution;
        public int layer;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_CapsuleBodyDef
    {
        public B2U_BodyDef body;
        public float ax;
        public float ay;
        public float bx;
        public float by;
        public float radius;
        public float density;
        public float friction;
        public float restitution;
        public int layer;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct B2U_ContactEvent
    {
        public IntPtr bodyA;
        public IntPtr bodyB;
        public B2U_Vec2 normal;
        public B2U_Vec2 point;
        public float separation;
        public int type;
        public int sensorMask;
    }

    public struct ContactEvent
    {
        public IntPtr bodyA;
        public IntPtr bodyB;
        public Vector2 normal;
        public Vector2 point;
        public float separation;
        public bool isTrigger;
        public B2U_ContactEventType type;
    }

    [DllImport(DllName)] private static extern IntPtr b2uCreateWorld(float gx, float gy);
    [DllImport(DllName)] private static extern void b2uDestroyWorld(IntPtr world);
    [DllImport(DllName)] private static extern void b2uStepEx(IntPtr world, float dt, int subSteps);
    [DllImport(DllName)] private static extern void b2uSetWorldGravity(IntPtr world, float gx, float gy);
    [DllImport(DllName)] private static extern void b2uGetWorldGravity(IntPtr world, out float gx, out float gy);

    [DllImport(DllName)] private static extern int b2uCreateBodies(IntPtr world, [In] B2U_BodyDef[] defs, int count, [Out] IntPtr[] outBodies);
    [DllImport(DllName)] private static extern int b2uCreateBoxBodies(IntPtr world, [In] B2U_BoxBodyDef[] defs, int count, [Out] IntPtr[] outBodies);
    [DllImport(DllName)] private static extern int b2uCreateCircleBodies(IntPtr world, [In] B2U_CircleBodyDef[] defs, int count, [Out] IntPtr[] outBodies);
    [DllImport(DllName)] private static extern int b2uCreateCapsuleBodies(IntPtr world, [In] B2U_CapsuleBodyDef[] defs, int count, [Out] IntPtr[] outBodies);
    [DllImport(DllName)] private static extern void b2uCreateCapsuleShape(IntPtr body, float ax, float ay, float bx, float by, float radius, float density, float friction, float restitution, int layer);
    [DllImport(DllName)] private static extern void b2uCreatePolygonShape(IntPtr body, [In] B2U_Vec2[] vertices, int count, float radius, float density, float friction, float restitution, int layer);
    [DllImport(DllName)] private static extern void b2uDestroyBodies([In, Out] IntPtr[] bodies, int count);
    [DllImport(DllName)] private static extern void b2uGetBodyTransform(IntPtr body, out float px, out float py, out float angle);
    [DllImport(DllName)] private static extern void b2uGetBodyTransformsBatch([In] IntPtr[] bodies, int count, [Out] float[] outPx, [Out] float[] outPy, [Out] float[] outAngle);
    [DllImport(DllName)] private static extern int b2uGetContactEvents(IntPtr world, [Out] B2U_ContactEvent[] outEvents, int capacity);

    public event Action<ContactEvent> OnTriggerEnter;
    public event Action<ContactEvent> OnTriggerExit;
    public event Action<ContactEvent> OnTriggerStay;
    public event Action<ContactEvent> OnCollisionEnter;
    public event Action<ContactEvent> OnCollisionExit;
    public event Action<ContactEvent> OnCollisionStay;
    public event Action<ContactEvent> OnTriggerHit;
    public event Action<ContactEvent> OnCollisionHit;

    private sealed class CreateBoxRequest
    {
        public B2U_BoxBodyDef def;
        public Action<IntPtr> onCreated;
    }

    private sealed class CreateCircleRequest
    {
        public B2U_CircleBodyDef def;
        public Action<IntPtr> onCreated;
    }

    private sealed class CreateCapsuleRequest
    {
        public B2U_CapsuleBodyDef def;
        public Action<IntPtr> onCreated;
    }

    private sealed class CreateBodyRequest
    {
        public B2U_BodyDef def;
        public Action<IntPtr> onCreated;
    }

    private readonly List<IntPtr> _bodies = new List<IntPtr>(128);
    private readonly List<CreateBoxRequest> _boxCreates = new List<CreateBoxRequest>(64);
    private readonly List<CreateCircleRequest> _circleCreates = new List<CreateCircleRequest>(64);
    private readonly List<CreateCapsuleRequest> _capsuleCreates = new List<CreateCapsuleRequest>(64);
    private readonly List<CreateBodyRequest> _bodyCreates = new List<CreateBodyRequest>(64);
    private readonly List<IntPtr> _destroyQueue = new List<IntPtr>(64);

    private readonly List<float> _px = new List<float>(128);
    private readonly List<float> _py = new List<float>(128);
    private readonly List<float> _angle = new List<float>(128);

    private B2U_ContactEvent[] _contactEvents = new B2U_ContactEvent[256];
    private readonly Dictionary<ulong, ContactEvent> _activeContacts = new Dictionary<ulong, ContactEvent>(256);

    public IntPtr World { get; private set; }

    public void Initialize(Vector2 gravity, int expectedBodies = 128, int contactBufferSize = 256)
    {
        if (World != IntPtr.Zero)
        {
            return;
        }

        World = b2uCreateWorld(gravity.x, gravity.y);
        _bodies.Capacity = Math.Max(_bodies.Capacity, expectedBodies);
        _px.Capacity = Math.Max(_px.Capacity, expectedBodies);
        _py.Capacity = Math.Max(_py.Capacity, expectedBodies);
        _angle.Capacity = Math.Max(_angle.Capacity, expectedBodies);

        if (contactBufferSize > 0)
        {
            _contactEvents = new B2U_ContactEvent[contactBufferSize];
        }
    }

    public void Shutdown()
    {
        if (World == IntPtr.Zero)
        {
            return;
        }

        if (_bodies.Count > 0)
        {
            var tmp = _bodies.ToArray();
            b2uDestroyBodies(tmp, tmp.Length);
        }

        _bodies.Clear();
        _destroyQueue.Clear();
        _boxCreates.Clear();
        _circleCreates.Clear();
        _capsuleCreates.Clear();
        _bodyCreates.Clear();
        _activeContacts.Clear();

        b2uDestroyWorld(World);
        World = IntPtr.Zero;
    }

    private void OnDestroy()
    {
        Shutdown();
    }

    public void EnqueueCreateBox(B2U_BoxBodyDef def, Action<IntPtr> onCreated = null)
    {
        _boxCreates.Add(new CreateBoxRequest { def = def, onCreated = onCreated });
    }

    public void EnqueueCreateCircle(B2U_CircleBodyDef def, Action<IntPtr> onCreated = null)
    {
        _circleCreates.Add(new CreateCircleRequest { def = def, onCreated = onCreated });
    }

    public void EnqueueCreateCapsule(B2U_CapsuleBodyDef def, Action<IntPtr> onCreated = null)
    {
        _capsuleCreates.Add(new CreateCapsuleRequest { def = def, onCreated = onCreated });
    }

    public void CreateCapsuleShape(IntPtr body, float ax, float ay, float bx, float by, float radius, float density, float friction, float restitution, int layer)
    {
        if (body == IntPtr.Zero)
        {
            return;
        }

        b2uCreateCapsuleShape(body, ax, ay, bx, by, radius, density, friction, restitution, layer);
    }

    public void CreatePolygonShape(IntPtr body, B2U_Vec2[] vertices, float radius, float density, float friction, float restitution, int layer)
    {
        if (body == IntPtr.Zero || vertices == null || vertices.Length < 3)
        {
            return;
        }

        b2uCreatePolygonShape(body, vertices, vertices.Length, radius, density, friction, restitution, layer);
    }

    public void EnqueueCreateBody(B2U_BodyDef def, Action<IntPtr> onCreated = null)
    {
        _bodyCreates.Add(new CreateBodyRequest { def = def, onCreated = onCreated });
    }

    public void EnqueueDestroy(IntPtr body)
    {
        if (body == IntPtr.Zero)
        {
            return;
        }

        _destroyQueue.Add(body);
    }

    public int BodyCount => _bodies.Count;

    public IReadOnlyList<IntPtr> Bodies => _bodies;

    public void SetGravity(Vector2 gravity)
    {
        if (World != IntPtr.Zero)
        {
            b2uSetWorldGravity(World, gravity.x, gravity.y);
        }
    }

    public Vector2 GetGravity()
    {
        if (World == IntPtr.Zero)
        {
            return Vector2.zero;
        }

        b2uGetWorldGravity(World, out float gx, out float gy);
        return new Vector2(gx, gy);
    }

    public void GetBodyTransform(IntPtr body, out Vector2 position, out float angle)
    {
        position = Vector2.zero;
        angle = 0f;
        if (body == IntPtr.Zero)
        {
            return;
        }

        b2uGetBodyTransform(body, out float px, out float py, out float a);
        position = new Vector2(px, py);
        angle = a;
    }

    public void GetBodyTransformsBatch(IReadOnlyList<IntPtr> bodies, float[] outPx, float[] outPy, float[] outAngle)
    {
        if (bodies == null || bodies.Count == 0)
        {
            return;
        }

        if (outPx == null || outPy == null || outAngle == null)
        {
            return;
        }

        var tmp = new IntPtr[bodies.Count];
        for (int i = 0; i < bodies.Count; ++i)
        {
            tmp[i] = bodies[i];
        }

        b2uGetBodyTransformsBatch(tmp, tmp.Length, outPx, outPy, outAngle);
    }

    public void Step(float dt, int subSteps = 8)
    {
        if (World == IntPtr.Zero)
        {
            return;
        }

        FlushDestroyQueue();
        FlushCreateQueue();

        b2uStepEx(World, dt, subSteps);
        DispatchContactEvents();
    }

    private void FlushDestroyQueue()
    {
        if (_destroyQueue.Count == 0)
        {
            return;
        }

        var toDestroy = _destroyQueue.ToArray();
        b2uDestroyBodies(toDestroy, toDestroy.Length);

        for (int i = _bodies.Count - 1; i >= 0; --i)
        {
            if (_destroyQueue.Contains(_bodies[i]))
            {
                _bodies.RemoveAt(i);
            }
        }

        _destroyQueue.Clear();
    }

    private void FlushCreateQueue()
    {
        if (_bodyCreates.Count > 0)
        {
            var defs = new B2U_BodyDef[_bodyCreates.Count];
            for (int i = 0; i < defs.Length; ++i)
            {
                defs[i] = _bodyCreates[i].def;
            }

            var outBodies = new IntPtr[defs.Length];
            b2uCreateBodies(World, defs, defs.Length, outBodies);

            for (int i = 0; i < outBodies.Length; ++i)
            {
                if (outBodies[i] != IntPtr.Zero)
                {
                    _bodies.Add(outBodies[i]);
                }
                _bodyCreates[i].onCreated?.Invoke(outBodies[i]);
            }

            _bodyCreates.Clear();
        }

        if (_boxCreates.Count > 0)
        {
            var defs = new B2U_BoxBodyDef[_boxCreates.Count];
            for (int i = 0; i < defs.Length; ++i)
            {
                defs[i] = _boxCreates[i].def;
            }

            var outBodies = new IntPtr[defs.Length];
            b2uCreateBoxBodies(World, defs, defs.Length, outBodies);

            for (int i = 0; i < outBodies.Length; ++i)
            {
                if (outBodies[i] != IntPtr.Zero)
                {
                    _bodies.Add(outBodies[i]);
                }
                _boxCreates[i].onCreated?.Invoke(outBodies[i]);
            }

            _boxCreates.Clear();
        }

        if (_circleCreates.Count > 0)
        {
            var defs = new B2U_CircleBodyDef[_circleCreates.Count];
            for (int i = 0; i < defs.Length; ++i)
            {
                defs[i] = _circleCreates[i].def;
            }

            var outBodies = new IntPtr[defs.Length];
            b2uCreateCircleBodies(World, defs, defs.Length, outBodies);

            for (int i = 0; i < outBodies.Length; ++i)
            {
                if (outBodies[i] != IntPtr.Zero)
                {
                    _bodies.Add(outBodies[i]);
                }
                _circleCreates[i].onCreated?.Invoke(outBodies[i]);
            }

            _circleCreates.Clear();
        }

        if (_capsuleCreates.Count > 0)
        {
            var defs = new B2U_CapsuleBodyDef[_capsuleCreates.Count];
            for (int i = 0; i < defs.Length; ++i)
            {
                defs[i] = _capsuleCreates[i].def;
            }

            var outBodies = new IntPtr[defs.Length];
            b2uCreateCapsuleBodies(World, defs, defs.Length, outBodies);

            for (int i = 0; i < outBodies.Length; ++i)
            {
                if (outBodies[i] != IntPtr.Zero)
                {
                    _bodies.Add(outBodies[i]);
                }
                _capsuleCreates[i].onCreated?.Invoke(outBodies[i]);
            }

            _capsuleCreates.Clear();
        }
    }

    private void DispatchContactEvents()
    {
        int eventCount = b2uGetContactEvents(World, _contactEvents, _contactEvents.Length);
        for (int i = 0; i < eventCount; ++i)
        {
            var raw = _contactEvents[i];
            bool isTrigger = raw.sensorMask != 0;

            var evt = new ContactEvent
            {
                bodyA = raw.bodyA,
                bodyB = raw.bodyB,
                normal = new Vector2(raw.normal.x, raw.normal.y),
                point = new Vector2(raw.point.x, raw.point.y),
                separation = raw.separation,
                isTrigger = isTrigger,
                type = (B2U_ContactEventType)raw.type
            };

            ulong key = BuildPairKey(raw.bodyA, raw.bodyB);

            switch (evt.type)
            {
                case B2U_ContactEventType.Begin:
                    _activeContacts[key] = evt;
                    if (isTrigger) OnTriggerEnter?.Invoke(evt);
                    else OnCollisionEnter?.Invoke(evt);
                    break;
                case B2U_ContactEventType.End:
                    _activeContacts.Remove(key);
                    if (isTrigger) OnTriggerExit?.Invoke(evt);
                    else OnCollisionExit?.Invoke(evt);
                    break;
                case B2U_ContactEventType.Hit:
                    if (isTrigger) OnTriggerHit?.Invoke(evt);
                    else OnCollisionHit?.Invoke(evt);
                    break;
            }
        }

        if (_activeContacts.Count > 0)
        {
            foreach (var kvp in _activeContacts)
            {
                var evt = kvp.Value;
                if (evt.isTrigger) OnTriggerStay?.Invoke(evt);
                else OnCollisionStay?.Invoke(evt);
            }
        }
    }

    private static ulong BuildPairKey(IntPtr a, IntPtr b)
    {
        ulong ua = unchecked((ulong)a.ToInt64());
        ulong ub = unchecked((ulong)b.ToInt64());
        return ua < ub ? (ua << 32) ^ ub : (ub << 32) ^ ua;
    }
}
