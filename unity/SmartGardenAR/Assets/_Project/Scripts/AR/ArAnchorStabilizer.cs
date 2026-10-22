using UnityEngine;

namespace SmartGarden.UI
{
    /// <summary>Filters only presentation; SDK tracking and interaction validity stay unchanged.</summary>
    public sealed class ArPoseSmoothing
    {
        public bool HasPose { get; private set; }
        public Pose Value { get; private set; } = new Pose(Vector3.zero, Quaternion.identity);

        public void Reset() => HasPose = false;

        public Pose Follow(Pose sample, float deltaTime)
        {
            if (!Finite(sample.position.x) || !Finite(sample.position.y) || !Finite(sample.position.z) ||
                !Finite(sample.rotation.x) || !Finite(sample.rotation.y) || !Finite(sample.rotation.z) || !Finite(sample.rotation.w)) return Value;
            if (!HasPose) { Value = sample; HasPose = true; return Value; }
            if (!Finite(deltaTime) || deltaTime <= 0) return Value;

            // Small pose noise is damped more than deliberate camera/marker movement.
            // Exponential response uses seconds rather than a fixed per-frame weight.
            float dt = Mathf.Min(deltaTime, .1f);
            float distance = Vector3.Distance(Value.position, sample.position);
            float angle = Quaternion.Angle(Value.rotation, sample.rotation);
            float positionHalfLife = Mathf.Lerp(.065f, .02f, Mathf.InverseLerp(.008f, .05f, distance));
            float rotationHalfLife = Mathf.Lerp(.08f, .025f, Mathf.InverseLerp(8f, 35f, angle));
            Value = new Pose(
                distance <= .0007f ? Value.position : Vector3.Lerp(Value.position, sample.position, Weight(dt, positionHalfLife)),
                angle <= .65f ? Value.rotation : Quaternion.Slerp(Value.rotation, sample.rotation, Weight(dt, rotationHalfLife)));
            return Value;
        }

        static float Weight(float dt, float halfLife) => 1f - Mathf.Exp(-Mathf.Log(2f) * dt / halfLife);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    // EasyAR's Update runs first. Filter before the runtime billboard and the
    // EventSystem so touch raycasts use the same presentation pose as rendering.
    [DefaultExecutionOrder(-100)]
    public sealed class ArAnchorStabilizer : MonoBehaviour
    {
        readonly ArPoseSmoothing filter = new ArPoseSmoothing();
        Transform source;
        Transform view;
        bool tracked;
        float lostAt = float.NegativeInfinity;

        public void Bind(Transform rawTarget, Transform cameraTransform)
        {
            source = rawTarget; view = cameraTransform; tracked = false; filter.Reset();
        }

        public void SetTracked(bool found)
        {
            if (found && !tracked && Time.unscaledTime - lostAt > .35f) filter.Reset();
            if (!found && tracked) lostAt = Time.unscaledTime;
            tracked = found;
        }

        void Update() => Step(Time.unscaledDeltaTime);

        public void Step(float deltaTime)
        {
            if (!source || !view) return;
            if (tracked)
                filter.Follow(new Pose(view.InverseTransformPoint(source.position),
                    Quaternion.Inverse(view.rotation) * source.rotation), deltaTime);
            if (!filter.HasPose) return;
            // Keep the SDK target untouched and retain the metric root's scale.
            // Reapply even when lost: raw parent updates must not move a frozen panel.
            transform.SetPositionAndRotation(view.TransformPoint(filter.Value.position), view.rotation * filter.Value.rotation);
        }

        void OnApplicationPause(bool paused) { if (paused) filter.Reset(); }
    }
}
