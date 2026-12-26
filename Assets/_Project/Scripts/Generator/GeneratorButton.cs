// Одна кнопка.

using System;
using UnityEngine;
using System.Collections;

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

    [Header("Testing")]
    [SerializeField] private bool coverOpenForTesting = true;

    private bool coverOpen;
    private bool indicatorPreview = false;

    public int ButtonIndex => buttonIndex;
    public bool IsActive => isActive;
    public bool IsGreen => isGreen;

    // Передаємо слухачам номер натиснутої кнопки.
    public event Action<int> ButtonPressed;
    [Header("Button Animation")]
    [SerializeField] private Transform movingPart;

    [SerializeField] private Vector3 offRotation = new Vector3(-12f, 0f, 0f);
    [SerializeField] private Vector3 onRotation = new Vector3(12f, 0f, 0f);

    [SerializeField] private float rotationDuration = 0.2f;

    private Quaternion baseRotation;
    private Coroutine rotationCoroutine;


    private void Awake()
    {
        coverOpen = coverOpenForTesting;

        if (movingPart != null)
            baseRotation = movingPart.localRotation;

        UpdateVisual();
        SetPoseImmediate();
    }

    // Перевіряємо дверцята й активність перед повідомленням контролера.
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
            // Якщо контролера немає, кнопку можна випробувати окремо.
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

    // Установлюємо початкові дані без анімації.
    public void Configure(int index, bool active, bool green)
    {
        buttonIndex = index;
        isActive = active;
        isGreen = green;

        UpdateVisual();
        SetPoseImmediate();
    }

    // Після зміни стану оновлюємо колір і запускаємо поворот.
    public void SetGreen(bool green)
    {
        if (isGreen == green)
            return;

        isGreen = green;

        UpdateVisual();
        AnimatePose();
    }

    public void SetCoverOpen(bool open)
    {
        coverOpen = open;
        indicatorPreview = false;
        UpdateVisual();
    }

    public void SetIndicatorPreview(bool visible)
    {
        indicatorPreview = visible;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (buttonRenderer == null)
            return;

        Material targetMaterial;

        // Попередній показ кольорів не відкриває доступ до натискання.
        if (!isActive || (!coverOpen && !indicatorPreview))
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


    private void SetPoseImmediate()
    {
        if (movingPart == null)
            return;

        if (rotationCoroutine != null)
        {
            StopCoroutine(rotationCoroutine);
            rotationCoroutine = null;
        }

        Vector3 targetRotation = isGreen
            ? onRotation
            : offRotation;

        movingPart.localRotation =
            baseRotation * Quaternion.Euler(targetRotation);
    }

    // Перед новим рухом зупиняємо попередню анімацію цієї кнопки.
    private void AnimatePose()
    {
        if (movingPart == null)
            return;

        if (rotationCoroutine != null)
            StopCoroutine(rotationCoroutine);

        rotationCoroutine = StartCoroutine(RotateButton());
    }

    private IEnumerator RotateButton()
    {
        Quaternion startRotation = movingPart.localRotation;

        Vector3 targetAngles = isGreen
            ? onRotation
            : offRotation;

        Quaternion targetRotation =
            baseRotation * Quaternion.Euler(targetAngles);

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, rotationDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            // SmoothStep пом’якшує початок і кінець, Slerp плавно змінює поворот.
            t = Mathf.SmoothStep(0f, 1f, t);

            movingPart.localRotation = Quaternion.Slerp(
                startRotation,
                targetRotation,
                t
            );

            yield return null;
        }

        movingPart.localRotation = targetRotation;
        rotationCoroutine = null;
    }
}
