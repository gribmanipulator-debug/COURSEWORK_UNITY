
using System;
using UnityEngine;

public class GeneratorButton : MonoBehaviour, IInteractable, IHasInteractionPrompt
{
    [Header("Button Settings")]
    [SerializeField] private int buttonIndex;
    [SerializeField] private bool isActive = true;
    [SerializeField] private bool isGreen = false;

    [Header("Visual")]
    [SerializeField] private Renderer buttonRenderer;

    [Header("Materials")]
    [SerializeField] private Material redMaterial;
    [SerializeField] private Material greenMaterial;
    [SerializeField] private Material disabledMaterial;
    [SerializeField] private Material offMaterial;

    [Header("Testing")]
    [SerializeField] private bool coverOpenForTesting = true;

    private bool coverOpen;

    public int ButtonIndex => buttonIndex;
    public bool IsActive => isActive;
    public bool IsGreen => isGreen;

    // The puzzle controller will subscribe to this event later.
    public event Action<int> ButtonPressed;

    private void Awake()
    {
        coverOpen = coverOpenForTesting;
        UpdateVisual();
    }

    public void Interact(PlayerInteractor interactor)
    {
        Debug.Log($"[Button] {gameObject.name} interacted. " +
            $"Active: {isActive}, Cover: {coverOpen}");

        if (!coverOpen || !isActive)
            return;

        if (ButtonPressed != null)
        {
            ButtonPressed.Invoke(buttonIndex);
        }
        else
        {
            // Temporary behavior for testing without a puzzle controller.
            SetGreen(!isGreen);
        }
    }

    public CursorIconType GetCursorIconType()
    {
        return coverOpen && isActive
            ? CursorIconType.Keypad
            : CursorIconType.Default;
    }

    public string GetInteractionPrompt()
    {
        return coverOpen && isActive
            ? "Натиснути кнопку"
            : "";
    }

    public void Configure(int index, bool active, bool green)
    {
        buttonIndex = index;
        isActive = active;
        isGreen = green;

        UpdateVisual();
    }

    public void SetGreen(bool green)
    {
        isGreen = green;
        UpdateVisual();
    }

    public void SetCoverOpen(bool open)
    {
        coverOpen = open;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (buttonRenderer == null)
            return;

        Material targetMaterial;

        if (!coverOpen)
        {
            targetMaterial = offMaterial;
        }
        else if (!isActive)
        {
            targetMaterial = disabledMaterial;
        }
        else if (isGreen)
        {
            targetMaterial = greenMaterial;
        }
        else
        {
            targetMaterial = redMaterial;
        }

        if (targetMaterial != null)
        {
            buttonRenderer.sharedMaterial = targetMaterial;
        }
    }
}
