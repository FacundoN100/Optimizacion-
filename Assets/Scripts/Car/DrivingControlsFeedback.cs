using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[Serializable]
public sealed class DrivingControlsFeedback : IUpdatable
{
    [SerializeField] private RectTransform wheelVisual;
    [SerializeField] private Image brakeImage;

    private PlayerInput playerInput;
    private InputAction move;
    private InputAction brake;
    private Color brakeColor;
    private bool wasPressed;
    private float angle;

    public void Initialize(PlayerInput input)
    {
        playerInput = input;
        if (brakeImage != null)
        {
            brakeColor = brakeImage.color;
            brakeImage.color = BrakeTint(false);
        }
    }

    public void Tick(float deltaTime)
    {
        if (playerInput == null || playerInput.actions == null) return;
        if (move == null || move.actionMap.asset != playerInput.actions)
        {
            move = playerInput.actions.FindAction("Move");
            brake = playerInput.actions.FindAction("Break");
        }

        float steer = move != null && move.enabled ? move.ReadValue<Vector2>().x : 0f;
        float next = Mathf.MoveTowards(angle, -steer * 45f, deltaTime * 360f);
        if (wheelVisual != null && next != angle)
        {
            angle = next;
            wheelVisual.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        bool pressed = brake != null && brake.enabled && brake.IsPressed();
        if (pressed == wasPressed) return;
        wasPressed = pressed;
        if (brakeImage != null) brakeImage.color = BrakeTint(pressed);
        if (pressed && ServiceLocator.TryGet<IGameAudio>(out var audio)) audio.PlayButtonClick();
    }

    private Color BrakeTint(bool pressed)
    {
        Color color = brakeColor;
        color.a *= pressed ? 1f : 0.68f;
        return color;
    }
}
