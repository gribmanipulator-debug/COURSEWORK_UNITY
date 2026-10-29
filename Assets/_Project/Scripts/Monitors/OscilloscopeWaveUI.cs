using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Процедурний графічний компонент для Unity UI, що рендерить динамічну хвилю осцилографа.
/// Працює без сторонніх бібліотек безпосередньо всередині Canvas.
/// Додайте цей компонент на порожній об'єкт всередині вікна осцилографа в Canvas.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class OscilloscopeWaveUI : MaskableGraphic
{
    [Header("Параметри хвилі (керуються слайдерами або кодом)")]
    [Range(1f, 100f)] public float frequency = 44.1f;
    [Range(0f, 100f)] public float amplitude = 30f;
    [Range(0f, 360f)] public float phase = 180f;
    public float animationSpeed = 3f;

    [Header("Візуальні параметри")]
    public float lineWidth = 3f;
    public int resolution = 160; // Кількість точок для гладкості кривої

    private float runningTime = 0f;

    void Update()
    {
        // Анімація біжучої хвилі
        runningTime += Time.deltaTime * animationSpeed;
        SetVerticesDirty(); // Змушує Unity перемалювати меш у поточному кадрі
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        float width = rect.width;
        float height = rect.height;
        float centerY = rect.yMin + height * 0.5f;

        Vector2 prevPoint = Vector2.zero;

        for (int i = 0; i <= resolution; i++)
        {
            float t = (float)i / resolution;
            float x = rect.xMin + t * width;

            // Формула синусоїди: Y = Center + sin(X * freq + phase + time) * Amplitude
            float radPhase = phase * Mathf.Deg2Rad;
            // Коефіцієнт частоти 0.12f дає чіткі виразні гребені замість пласкої прямої лінії
            float freqFactor = frequency * 0.12f;
            // Множник 2.0f дає гарну виразну висоту хвилі на широкому екрані (1232x260px)
            float y = centerY + Mathf.Sin((t * freqFactor * Mathf.PI * 2f) + radPhase + runningTime) * (amplitude * 2.0f);

            Vector2 currentPoint = new Vector2(x, y);

            if (i > 0)
            {
                // Будуємо прямокутний сегмент (quad) між двома сусідніми точками для товщини лінії
                Vector2 dir = (currentPoint - prevPoint).normalized;
                Vector2 normal = new Vector2(-dir.y, dir.x) * (lineWidth * 0.5f);

                int vIndex = vh.currentVertCount;

                UIVertex v1 = UIVertex.simpleVert;
                v1.color = color;
                v1.position = prevPoint + normal;
                vh.AddVert(v1);

                UIVertex v2 = UIVertex.simpleVert;
                v2.color = color;
                v2.position = prevPoint - normal;
                vh.AddVert(v2);

                UIVertex v3 = UIVertex.simpleVert;
                v3.color = color;
                v3.position = currentPoint - normal;
                vh.AddVert(v3);

                UIVertex v4 = UIVertex.simpleVert;
                v4.color = color;
                v4.position = currentPoint + normal;
                vh.AddVert(v4);

                vh.AddTriangle(vIndex, vIndex + 1, vIndex + 2);
                vh.AddTriangle(vIndex + 2, vIndex + 3, vIndex);
            }

            prevPoint = currentPoint;
        }
    }

    /// <summary>
    /// Метод для швидкої передачі значень зі слайдерів гравця
    /// </summary>
    public void SetParameters(float newFreq, float newGain, float newPhase)
    {
        frequency = newFreq;
        amplitude = newGain;
        phase = newPhase;
        SetVerticesDirty();
    }
}
