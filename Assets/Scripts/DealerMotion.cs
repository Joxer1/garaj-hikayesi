using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using CarMaterial = UnityEngine.PhysicsMaterial;
using CarMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#else
using CarMaterial = UnityEngine.PhysicMaterial;
using CarMaterialCombine = UnityEngine.PhysicMaterialCombine;
#endif

/// <summary>Standalone first-person and low-speed test-drive controller.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class DealerMotion : MonoBehaviour
{
    public event Action Interacted;

    public bool IsDriving => vehicle != null;
    public Transform CurrentVehicle => vehicle;
    public float SpeedKph => body ? ReadVelocity(body).magnitude * 3.6f : 0f;
    public Ray LookRay => view ? new Ray(view.transform.position, view.transform.forward) : new Ray(transform.position, transform.forward);
    public bool IsPaused { get; private set; }
    public float MouseSensitivity { get; set; } = 2.15f;

    CharacterController capsule;
    Camera view;
    Transform vehicle;
    Rigidbody body;
    Bounds vehicleBounds;
    Vector3 localExit;
    float pitch, yaw, vehicleLookYaw, vehicleLookPitch, verticalSpeed, walkCycle, walkBob;
    float throttle, steering, smoothedSteering;
    bool handbrake, cockpit;
    sealed class WheelVisual
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 spinAxis;
        public Vector3 steeringAxis;
        public float radius;
        public float phase;
        public bool front;
    }

    readonly List<WheelVisual> wheels = new List<WheelVisual>(4);
    float visualSteering;
    static CarMaterial chassisMaterial;
    readonly RaycastHit[] hits = new RaycastHit[24];

    public void Initialize(Camera playerCamera)
    {
        if (!playerCamera) throw new ArgumentNullException(nameof(playerCamera));
        capsule = GetComponent<CharacterController>();
        capsule.height = 1.78f;
        capsule.radius = .32f;
        capsule.center = Vector3.up * .89f;
        capsule.stepOffset = .29f;
        capsule.minMoveDistance = 0f;
        view = playerCamera;
        yaw = transform.eulerAngles.y;
        UpdateView(true);
    }

    public void SetCursorCaptured(bool captured)
    {
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        throttle = steering = smoothedSteering = 0f;
        handbrake = false;
        SetCursorCaptured(!paused);
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (!capsule || IsDriving) return;
        capsule.enabled = false;
        yaw = rotation.eulerAngles.y;
        pitch = verticalSpeed = walkBob = 0f;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        capsule.enabled = true;
        UpdateView(true);
    }

    /// <summary>Vehicle root is oriented with +Z forward and has a positive unit scale.
    /// exitPosition is a world-space suggestion at the start of the drive; it follows the car.</summary>
    public bool EnterVehicle(Transform car, Vector3 exitPosition)
    {
        if (!car || !capsule || !view || IsDriving || car == transform || car.IsChildOf(transform)) return false;
        vehicleBounds = Measure(car);
        localExit = car.InverseTransformPoint(exitPosition);
        if ((localExit - vehicleBounds.center).sqrMagnitude < .3f)
            localExit = new Vector3(vehicleBounds.min.x - .7f, vehicleBounds.min.y + .05f, vehicleBounds.center.z);

        body = car.GetComponent<Rigidbody>();
        if (!body) body = car.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        // FBX meshes are visual; any supplied non-convex mesh is unsuitable for a dynamic body.
        bool hasSolidCollider = false;
        foreach (var c in car.GetComponentsInChildren<Collider>())
        {
            if (c.attachedRigidbody != body) continue;
            var mesh = c as MeshCollider;
            if (mesh && !mesh.convex && !mesh.isTrigger) mesh.enabled = false;
            if (c.enabled && !c.isTrigger && !(c is WheelCollider)) hasSolidCollider = true;
        }
        if (!hasSolidCollider)
        {
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.center = vehicleBounds.center;
            box.size = vehicleBounds.size;
        }
        // Use our simulated tire grip, not the ground collider's static friction.
        // Otherwise the car may be unable to start on ordinary high-friction ground.
        if (!chassisMaterial)
            chassisMaterial = new CarMaterial("Dealer Arcade Chassis") {
                staticFriction = 0f, dynamicFriction = 0f, bounciness = 0f,
                frictionCombine = CarMaterialCombine.Minimum
            };
        foreach (var c in car.GetComponentsInChildren<Collider>())
            if (c.attachedRigidbody == body && c.enabled && !c.isTrigger && !(c is WheelCollider))
                c.sharedMaterial = chassisMaterial;
        body.mass = 1250f;
        body.centerOfMass = new Vector3(vehicleBounds.center.x, Mathf.Lerp(vehicleBounds.min.y, vehicleBounds.max.y, .33f), vehicleBounds.center.z);
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.isKinematic = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        StopBody(body);

        vehicle = car;
        RegisterWheels(car);
        capsule.enabled = false;
        throttle = steering = smoothedSteering = 0f;
        cockpit = false;
        vehicleLookYaw = vehicleLookPitch = 0f;
        UpdateView(true);
        return true;
    }

    public void ExitVehicle()
    {
        if (!IsDriving) return;
        Transform car = vehicle;
        Vector3[] spots = {
            car.TransformPoint(localExit),
            car.TransformPoint(new Vector3(vehicleBounds.center.x * 2f - localExit.x, localExit.y, localExit.z)),
            car.TransformPoint(vehicleBounds.center + Vector3.back * (vehicleBounds.extents.z + .85f)),
            car.TransformPoint(vehicleBounds.center + Vector3.forward * (vehicleBounds.extents.z + .85f))
        };
        bool found = false;
        Vector3 exit = default;
        foreach (Vector3 spot in spots)
        {
            if (TryFindFreeExit(spot, out exit)) { found = true; break; }
        }
        // Stay aboard if every nearby exit is obstructed.
        if (!found) return;
        StopBody(body);
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        foreach (var wheel in wheels)
            if (wheel.bone) wheel.bone.localRotation = Quaternion.AngleAxis(wheel.phase, wheel.spinAxis) * wheel.rest;
        wheels.Clear();
        vehicle = null;
        body = null;
        Teleport(exit, Quaternion.Euler(0f, car.eulerAngles.y, 0f));
    }

    bool TryFindFreeExit(Vector3 wanted, out Vector3 exit)
    {
        exit = wanted;
        Ray down = new Ray(wanted + Vector3.up * 1.2f, Vector3.down);
        if (!CastWorld(down, 2.8f, 0f, out float distance, excludeVehicle: true)) return false;
        exit = down.GetPoint(distance) + Vector3.up * .045f;
        const float radius = .31f;
        return !Physics.CheckCapsule(exit + Vector3.up * radius, exit + Vector3.up * 1.45f,
            radius, ~0, QueryTriggerInteraction.Ignore);
    }

    void RegisterWheels(Transform car)
    {
        wheels.Clear();
        visualSteering = 0f;
        foreach (var mesh in car.GetComponentsInChildren<MeshRenderer>())
        {
            var n = mesh.name.ToLowerInvariant();
            bool front = n.Contains("frontleftwheel") || n.Contains("frontrightwheel") || n.Contains("frontwheel_") || n.Contains("wheel-front-");
            bool rear = n.Contains("backwheels") || n.Contains("wheel-back-");
            Transform pivot = mesh.transform;
            if ((!front && !rear) || pivot == car || !pivot.parent) continue;
            wheels.Add(new WheelVisual {
                bone = pivot, rest = pivot.localRotation, front = front,
                radius = Mathf.Max(.09f, mesh.bounds.extents.y),
                spinAxis = pivot.parent.InverseTransformDirection(car.right),
                steeringAxis = pivot.parent.InverseTransformDirection(car.up)
            });
        }
    }

    void AnimateWheels()
    {
        if (!IsDriving || !body || wheels.Count == 0) return;
        float dt = Time.deltaTime;
        float speed = Vector3.Dot(ReadVelocity(body), vehicle.forward);
        visualSteering = Mathf.MoveTowards(visualSteering, smoothedSteering * 31f, dt * 160f);
        foreach (var wheel in wheels)
        {
            if (!wheel.bone) continue;
            wheel.phase = Mathf.Repeat(wheel.phase + speed / wheel.radius * Mathf.Rad2Deg * dt, 360f);
            var orientation = Quaternion.AngleAxis(wheel.phase, wheel.spinAxis) * wheel.rest;
            if (wheel.front) orientation = Quaternion.AngleAxis(visualSteering, wheel.steeringAxis) * orientation;
            wheel.bone.localRotation = orientation;
        }
    }

    static Vector3 ReadVelocity(Rigidbody rigidbody)
    {
#if UNITY_6000_0_OR_NEWER
        return rigidbody.linearVelocity;
#else
        return rigidbody.velocity;
#endif
    }

    static void StopBody(Rigidbody rigidbody)
    {
#if UNITY_6000_0_OR_NEWER
        rigidbody.linearVelocity = Vector3.zero;
#else
        rigidbody.velocity = Vector3.zero;
#endif
        rigidbody.angularVelocity = Vector3.zero;
    }

    static Bounds Measure(Transform car)
    {
        var result = new Bounds(new Vector3(0f, .65f, 0f), new Vector3(1.7f, 1.3f, 4f));
        bool initialized = false;
        foreach (var renderer in car.GetComponentsInChildren<Renderer>())
        {
            Bounds b = renderer.localBounds;
            for (int i = 0; i < 8; i++)
            {
                var p = car.InverseTransformPoint(renderer.transform.TransformPoint(b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f))));
                if (!initialized) { result = new Bounds(p, Vector3.zero); initialized = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    void Update()
    {
        if (!view || !capsule || IsPaused || Cursor.lockState != CursorLockMode.Locked) return;
        float mx = Input.GetAxisRaw("Mouse X") * MouseSensitivity;
        float my = Input.GetAxisRaw("Mouse Y") * MouseSensitivity;
        float lateral = ((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) ? 1f : 0f)
                      - ((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) ? 1f : 0f);
        float forward = ((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1f : 0f)
                      - ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1f : 0f);
        if (IsDriving)
        {
            throttle = forward;
            steering = lateral;
            handbrake = Input.GetKey(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.C))
            {
                cockpit = !cockpit;
                vehicleLookPitch = vehicleLookYaw = 0f;
            }
            vehicleLookYaw = Mathf.Clamp(vehicleLookYaw + mx, -115f, 115f);
            vehicleLookPitch = Mathf.Clamp(vehicleLookPitch - my, -45f, 45f);
        }
        else
        {
            pitch = Mathf.Clamp(pitch - my, -85f, 85f);
            yaw = Mathf.Repeat(yaw + mx, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            bool ground = capsule.isGrounded;
            if (ground && verticalSpeed < 0f) verticalSpeed = -2f;
            if (ground && Input.GetKeyDown(KeyCode.Space)) verticalSpeed = 4.6f;
            verticalSpeed += Physics.gravity.y * 1.85f * Time.deltaTime;
            bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            Vector3 stride = Vector3.ClampMagnitude(new Vector3(lateral, 0f, forward), 1f);
            Vector3 displacement = transform.TransformDirection(stride) * (sprint ? 6.15f : 3.75f);
            CollisionFlags contact = capsule.Move((displacement + Vector3.up * verticalSpeed) * Time.deltaTime);
            if ((contact & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            Vector3 realSpeed = Vector3.ProjectOnPlane(capsule.velocity, Vector3.up);
            bool bobbing = realSpeed.sqrMagnitude > .12f && (contact & CollisionFlags.Below) != 0;
            if (bobbing) walkCycle = Mathf.Repeat(walkCycle + realSpeed.magnitude * 2.55f * Time.deltaTime, Mathf.PI * 2f);
            walkBob = Mathf.MoveTowards(walkBob, bobbing ? (sprint ? .033f : .021f) : 0f, .22f * Time.deltaTime);
        }
        if (Input.GetKeyDown(KeyCode.E)) Interacted?.Invoke();
    }

    void FixedUpdate()
    {
        if (!IsDriving || !body) return;
        float dt = Time.fixedDeltaTime;
        bool canDrive = !IsPaused && Cursor.lockState == CursorLockMode.Locked;
        float gas = canDrive ? throttle : 0f;
        bool braking = canDrive && handbrake;
        smoothedSteering = Mathf.MoveTowards(smoothedSteering, canDrive ? steering : 0f, 5f * dt);
        Vector3 velocity = ReadVelocity(body);
        float z = Vector3.Dot(velocity, vehicle.forward);
        float x = Vector3.Dot(velocity, vehicle.right);
        Vector3 check = vehicle.TransformPoint(new Vector3(vehicleBounds.center.x, vehicleBounds.min.y + .22f, vehicleBounds.center.z));
        if (!CastWorld(new Ray(check, Vector3.down), .68f, 0f, out _, excludeVehicle: true)) return;

        // Drive, brake, reverse, and tire grip are separate controls; let Unity resolve
        // collision response instead of overwriting rigidbody velocity after every hit.
        float target = braking ? 0f : gas > 0f ? 19f : gas < 0f ? -6.4f : 0f;
        float accel = braking ? 14f : Mathf.Abs(gas) < .01f ? 1.05f : gas * z < -.45f ? 10f : 5.7f;
        float delta = Mathf.Clamp((target - z) / dt, -accel, accel);
        // Lateral traction concept adapted from eviltwo/UniKart (MIT): transform
        // velocity to vehicle space and apply the opposing side-slip to the body.
        float sideGrip = braking ? 2.8f : 8.3f;
        float sideAccel = Mathf.Clamp(-x * sideGrip, -11.5f, 11.5f);
        body.AddForce(vehicle.forward * delta + vehicle.right * sideAccel, ForceMode.Acceleration);

        float start = Mathf.InverseLerp(.35f, 3.6f, Mathf.Abs(z));
        float high = Mathf.Lerp(1f, .44f, Mathf.InverseLerp(6.5f, 19f, Mathf.Abs(z)));
        float turn = smoothedSteering * Mathf.Sign(z) * start * high * (braking ? 95f : 73f);
        body.angularVelocity = Vector3.up * (turn * Mathf.Deg2Rad);
    }

    void LateUpdate()
    {
        AnimateWheels();
        if (view) UpdateView(false);
    }

    void UpdateView(bool immediate)
    {
        var cam = view.transform;
        if (!IsDriving)
        {
            Vector3 eye = transform.TransformPoint(new Vector3(Mathf.Sin(walkCycle * .5f) * walkBob * .33f, 1.66f + Mathf.Sin(walkCycle) * walkBob, 0f));
            cam.SetPositionAndRotation(eye, Quaternion.Euler(pitch, yaw, 0f));
            return;
        }

        Vector3 origin = vehicle.TransformPoint(new Vector3(vehicleBounds.center.x, vehicleBounds.max.y + .22f, vehicleBounds.center.z));
        Quaternion orbit = Quaternion.Euler(vehicleLookPitch + (cockpit ? 1f : 12f), vehicle.eulerAngles.y + vehicleLookYaw, 0f);
        if (cockpit)
        {
            // Position above the dash; valid with both opaque and open-window models.
            var bonnet = new Vector3(vehicleBounds.center.x - vehicleBounds.extents.x * .3f,
                vehicleBounds.max.y + .08f, vehicleBounds.center.z + vehicleBounds.extents.z * .25f);
            cam.SetPositionAndRotation(vehicle.TransformPoint(bonnet), orbit);
            return;
        }

        float distance = Mathf.Clamp(vehicleBounds.extents.z * 2.2f, 3.2f, 7.5f);
        Vector3 back = orbit * Vector3.back;
        if (CastWorld(new Ray(origin, back), distance, .12f, out float obstacle, excludeVehicle: true))
            distance = Mathf.Max(.14f, obstacle - .13f);
        Vector3 rest = origin + back * distance;
        float t = immediate ? 1f : 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        // Never smooth through a newly discovered wall.
        if ((cam.position - origin).sqrMagnitude > distance * distance) t = 1f;
        cam.SetPositionAndRotation(Vector3.Lerp(cam.position, rest, t), orbit);
    }

    bool CastWorld(Ray ray, float range, float radius, out float distance, bool excludeVehicle)
    {
        int count = radius > 0f
            ? Physics.SphereCastNonAlloc(ray, radius, hits, range, ~0, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(ray, hits, range, ~0, QueryTriggerInteraction.Ignore);
        distance = range;
        bool found = false;
        for (int i = 0; i < count; ++i)
        {
            Collider collider = hits[i].collider;
            if (!collider || collider.transform.IsChildOf(transform) ||
                (excludeVehicle && vehicle && collider.transform.IsChildOf(vehicle))) continue;
            if (hits[i].distance < distance) { distance = hits[i].distance; found = true; }
        }
        return found;
    }
}
