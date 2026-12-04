using System;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public sealed class CarController : IFixedUpdatable
{
    [SerializeField, Min(1f)] private float cruiseSpeed = 54f;
    [SerializeField, Min(1f)] private float acceleration = 72f;
    [SerializeField, Range(0.1f, 1f)] private float driftSpeedFraction = 0.78f;
    [SerializeField] private float DriftSteerAngle = 6f;
    [SerializeField] private float Downforce = 5f;
    [SerializeField] private Rigidbody body;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ParticleSystem[] driftSmoke;
    [SerializeField, Min(0f)] private float smokeMinSpeed = 3f;

    private InputAction moveAction;
    private InputAction brakeAction;
    private bool isDrifting;
    private bool canMove;
    private bool smokeEnabled;
    private bool smokeEmitting;
    private float smokeGraceRemaining;
    // 1 = velocidad normal. Con la pastilla de poder sube (lo cambia SetSpeedMultiplier).
    private float speedMultiplier = 1f;

    public bool IsConfigured => body != null && playerInput != null;
    public Rigidbody Body => body;
    public PlayerInput Input => playerInput;
    public bool IsSkidding => smokeEmitting;
    public float SpeedLimit => cruiseSpeed;

    public void Initialize()
    {
        body.constraints = RigidbodyConstraints.FreezeRotationX
            | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
        body.centerOfMass = new Vector3(0f, -0.5f, 0f);
        body.interpolation = RigidbodyInterpolation.Interpolate;
        moveAction = null;
        brakeAction = null;
        isDrifting = false;
        canMove = false;
        smokeEnabled = true;
        smokeEmitting = false;
        smokeGraceRemaining = 0f;
        speedMultiplier = 1f;
        if (driftSmoke != null)
            foreach (ParticleSystem smoke in driftSmoke)
                if (smoke != null) smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void TickPhysics(float deltaTime)
    {
        if (!IsConfigured || !body.gameObject.activeInHierarchy)
        {
            StopDriftSmoke();
            return;
        }
        if (!canMove)
        {
            body.velocity = Vector3.zero;
            StopDriftSmoke();
            return;
        }

        InputActionAsset actions = playerInput.actions;
        if (actions == null)
        {
            StopDriftSmoke();
            return;
        }
        if (moveAction == null || moveAction.actionMap.asset != actions)
        {
            moveAction = actions.FindAction("Move", true);
            brakeAction = actions.FindAction("Break");
        }
        if (brakeAction != null) isDrifting = brakeAction.enabled && brakeAction.IsPressed();
        float steering = moveAction.ReadValue<Vector2>().x;
        Transform carTransform = body.transform;
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.velocity, carTransform.up);
        float speed = planarVelocity.magnitude;
        float boostedSpeed = cruiseSpeed * speedMultiplier;
        float targetSpeed = isDrifting ? boostedSpeed * driftSpeedFraction : boostedSpeed;
        float nextSpeed = Mathf.MoveTowards(speed, targetSpeed, acceleration * deltaTime);
        // Less lateral grip lets the body turn ahead of its direction of travel during a drift.
        float grip = isDrifting ? 3.6f : 9f;
        Vector3 direction = carTransform.forward;
        if (speed > 0.1f)
        {
            Vector3 travel = planarVelocity / speed;
            // A head-on impact can reverse travel. Recover around the car's up axis.
            float headingError = Vector3.SignedAngle(travel, direction, carTransform.up);
            direction = Quaternion.AngleAxis(headingError * Mathf.Clamp01(grip * deltaTime), carTransform.up) * travel;
        }
        body.AddForce(direction * nextSpeed - planarVelocity, ForceMode.VelocityChange);
        float steerAngle = isDrifting ? DriftSteerAngle : DriftSteerAngle * 0.5f;
        // The wheel must also let the driver turn away from a wall while the car is blocked.
        float yawRate = Mathf.Max(65f, nextSpeed * steerAngle);
        float yaw = steering * yawRate * deltaTime;
        body.MoveRotation(body.rotation * Quaternion.Euler(0f, yaw, 0f));
        body.AddForce(-carTransform.up * Downforce, ForceMode.Acceleration);
        UpdateDriftSmoke(steering, planarVelocity, carTransform.right, deltaTime);
    }

    public void Break(InputAction.CallbackContext context)
    {
        if (context.performed) isDrifting = true;
        else if (context.canceled)
        {
            isDrifting = context.action != null && context.action.enabled && context.action.IsPressed();
            if (!isDrifting) StopDriftSmoke();
        }
    }

    // La usa el GameManager cuando el jugador agarra o pierde el poder.
    public void SetSpeedMultiplier(float multiplier) => speedMultiplier = multiplier;

    public void SetMovementEnabled(bool value)
    {
        canMove = value;
        if (!value) StopDriftSmoke();
    }

    public void SetDriftSmokeEnabled(bool value)
    {
        smokeEnabled = value;
        if (!value) StopDriftSmoke();
    }

    public void StopDriftSmoke()
    {
        smokeGraceRemaining = 0f;
        SetSmokeEmission(false);
    }

    private void UpdateDriftSmoke(float steering, Vector3 velocity, Vector3 right, float deltaTime)
    {
        float speedSquared = velocity.sqrMagnitude;
        float minSpeed = smokeMinSpeed * (smokeEmitting ? 0.7f : 1f);
        if (!smokeEnabled || !isDrifting || speedSquared < Mathf.Max(0.01f, minSpeed * minSpeed))
        {
            StopDriftSmoke();
            return;
        }

        float sidewaysSpeed = Vector3.Dot(velocity, right);
        float steeringThreshold = smokeEmitting ? 0.05f : 0.1f;
        bool sliding = sidewaysSpeed * sidewaysSpeed >= speedSquared * 0.0144f;
        if (Mathf.Abs(steering) >= steeringThreshold || sliding) smokeGraceRemaining = 0.12f;
        else smokeGraceRemaining = Mathf.Max(0f, smokeGraceRemaining - deltaTime);
        SetSmokeEmission(smokeGraceRemaining > 0f);
    }

    private void SetSmokeEmission(bool emitting)
    {
        smokeEmitting = emitting;
        if (driftSmoke == null) return;
        foreach (ParticleSystem smoke in driftSmoke)
        {
            if (smoke == null || !smoke.gameObject.activeInHierarchy) continue;
            if (emitting)
            {
                if (smoke.isEmitting && !smoke.isPaused) continue;
                var emission = smoke.emission;
                emission.enabled = true;
                smoke.Play(false);
                if (smoke.particleCount == 0) smoke.Emit(1);
            }
            else if (smoke.isEmitting || smoke.isPaused)
                smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
