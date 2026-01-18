using UnityEngine;

public sealed class Box2DUnitySample : MonoBehaviour
{
    [SerializeField] private Box2DUnityBridge _bridge;
    private readonly System.Collections.Generic.Dictionary<System.IntPtr, BodyInfo> _bodyInfo =
        new System.Collections.Generic.Dictionary<System.IntPtr, BodyInfo>(256);

    private sealed class BodyInfo
    {
        public int id;
        public int team;
        public float damage;
    }

    private void Start()
    {
        if (_bridge == null)
        {
            _bridge = gameObject.AddComponent<Box2DUnityBridge>();
        }

        _bridge.Initialize(new Vector2(0.0f, -9.81f));
        _bridge.OnCollisionEnter += OnCollisionEnter;
        _bridge.OnCollisionExit += OnCollisionExit;
        _bridge.OnCollisionStay += OnCollisionStay;
        _bridge.OnTriggerEnter += OnTriggerEnter;
        _bridge.OnTriggerExit += OnTriggerExit;
        _bridge.OnTriggerStay += OnTriggerStay;
        _bridge.OnCollisionHit += OnCollisionHit;
        _bridge.OnTriggerHit += OnTriggerHit;

        var ground = MakeBodyDef(Box2DUnityBridge.B2U_BodyType.Static, new Vector2(0f, 0f));
        var groundBox = new Box2DUnityBridge.B2U_BoxBodyDef
        {
            body = ground,
            hx = 10f,
            hy = 0.5f,
            density = 0f,
            friction = 0.6f,
            restitution = 0f,
            layer = 0
        };
        _bridge.EnqueueCreateBox(groundBox, body =>
        {
            _bodyInfo[body] = new BodyInfo
            {
                id = 1,
                team = 0,
                damage = 0f
            };
        });

        for (int i = 0; i < 3; ++i)
        {
            var def = MakeBodyDef(Box2DUnityBridge.B2U_BodyType.Dynamic, new Vector2(i * 1.5f, 5f));
            var box = new Box2DUnityBridge.B2U_BoxBodyDef
            {
                body = def,
                hx = 0.5f,
                hy = 0.5f,
                density = 1f,
                friction = 0.6f,
                restitution = 0f,
                layer = 0
            };
            int bodyId = 100 + i;
            int teamId = (i % 2) + 1;
            _bridge.EnqueueCreateBox(box, body =>
            {
                _bodyInfo[body] = new BodyInfo
                {
                    id = bodyId,
                    team = teamId,
                    damage = 10f
                };
            });
        }

        var capsuleDef = MakeBodyDef(Box2DUnityBridge.B2U_BodyType.Dynamic, new Vector2(-2f, 6f));
        var capsule = new Box2DUnityBridge.B2U_CapsuleBodyDef
        {
            body = capsuleDef,
            ax = 0f,
            ay = -0.75f,
            bx = 0f,
            by = 0.75f,
            radius = 0.35f,
            density = 1f,
            friction = 0.6f,
            restitution = 0f,
            layer = 0
        };
        _bridge.EnqueueCreateCapsule(capsule, body =>
        {
            _bodyInfo[body] = new BodyInfo
            {
                id = 200,
                team = 2,
                damage = 15f
            };
        });
    }

    private void FixedUpdate()
    {
        _bridge.Step(Time.fixedDeltaTime, 8);
    }

    private void OnCollisionEnter(Box2DUnityBridge.ContactEvent evt)
    {
        if (!_bodyInfo.TryGetValue(evt.bodyA, out var a) ||
            !_bodyInfo.TryGetValue(evt.bodyB, out var b))
        {
            return;
        }

        if (a.team != b.team)
        {
            Debug.Log($"Collision: {a.id} -> {b.id}, damage={a.damage}");
        }
    }

    private void OnCollisionExit(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle collision exit.
    }

    private void OnCollisionStay(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle collision stay.
    }

    private void OnCollisionHit(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle collision hit.
    }

    private void OnTriggerEnter(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle trigger enter.
    }

    private void OnTriggerExit(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle trigger exit.
    }

    private void OnTriggerStay(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle trigger stay.
    }

    private void OnTriggerHit(Box2DUnityBridge.ContactEvent evt)
    {
        // Handle trigger hit.
    }

    private static Box2DUnityBridge.B2U_BodyDef MakeBodyDef(Box2DUnityBridge.B2U_BodyType type, Vector2 pos)
    {
        return new Box2DUnityBridge.B2U_BodyDef
        {
            type = (int)type,
            position = new Box2DUnityBridge.B2U_Vec2 { x = pos.x, y = pos.y },
            angle = 0.0f,
            linearVelocity = new Box2DUnityBridge.B2U_Vec2 { x = 0.0f, y = 0.0f },
            angularVelocity = 0.0f,
            gravityScale = 1.0f,
            linearDamping = 0.0f,
            angularDamping = 0.0f,
            allowSleep = 1,
            fixedRotation = 0,
            isBullet = 0
        };
    }
}
