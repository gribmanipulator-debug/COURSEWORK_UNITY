
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class VerletWire : MonoBehaviour
{
    [Header("Connections")]
    [SerializeField] private Transform startAnchor;
    [SerializeField] private Transform plug;

    [Header("Wire Physics")]
    [SerializeField, Range(2, 40)] private int minSegments = 5;
    [SerializeField, Range(5, 40)] private int segments = 24;

    [SerializeField] private float maxWireLength = 1.5f;
    [SerializeField] private float gravity = 9.81f;
    [SerializeField, Range(0f, 1f)] private float damping = 0.98f;
    [SerializeField, Range(1, 40)] private int iterations = 40;

    [Header("Extension")]
    [SerializeField] private float slackMultiplier = 1f;

    [Header("Tension")]
    [SerializeField] private float tautDistance = 0.02f;
    [SerializeField, Range(0f, 1f)]
    private float tautStrength = 0.07f;

    private LineRenderer lineRenderer;
    private Vector3[] points;
    private Vector3[] previousPoints;

    private int activeSegments;
    private float currentWireLength;
    private bool isExtended;
    private bool isDragging;
    public float CurrentWireLength => currentWireLength;
    public float SlackMultiplier => Mathf.Max(1f, slackMultiplier);

    public void RetractWire(float length)
    {
        float distance = Vector3.Distance(
            startAnchor.position,
            plug.position
        );

        currentWireLength = Mathf.Clamp(
            Mathf.Max(length, distance * slackMultiplier),
            0f,
            maxWireLength
        );
    }

    private void Start()
    {
        if (startAnchor == null || plug == null)
        {
            Debug.LogError(
                "VerletWire: Missing connections!", this
            );
            enabled = false;
            return;
        }

        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.widthMultiplier = 0.025f;
        lineRenderer.numCapVertices = 6;

        ResetWire();
    }

    private void FixedUpdate()
    {
        if (startAnchor == null || plug == null)
            return;

        Vector3 start = startAnchor.position;
        Vector3 direction = plug.position - start;
        float distance = direction.magnitude;

        float maximum = Mathf.Max(0.01f, maxWireLength);

        if (distance > maximum)
        {
            plug.position =
                start + direction.normalized * maximum;

            distance = maximum;
        }

        if (!isExtended)
        {
            if (distance < 0.001f)
                return;

            InitializeWire();

            isExtended = true;
            lineRenderer.enabled = true;
        }

        float requiredLength = distance * slackMultiplier;

        currentWireLength = Mathf.Clamp(
            Mathf.Max(currentWireLength, requiredLength),
            0f,
            maximum
        );

        UpdateSegmentCount();

        SimulateWire();
        ApplyTension(distance);
    }

    private void InitializeWire()
    {
        for (int i = 0; i <= activeSegments; i++)
        {
            float t = (float)i / activeSegments;

            Vector3 position = Vector3.Lerp(
                startAnchor.position,
                plug.position,
                t
            );

            points[i] = position;
            previousPoints[i] = position;
        }
    }

    private void UpdateSegmentCount()
    {
        int maximumSegments = Mathf.Max(
            minSegments, segments
        );

        float progress = Mathf.Clamp01(
            currentWireLength /
            Mathf.Max(0.01f, maxWireLength)
        );

        int desiredSegments = Mathf.RoundToInt(
            Mathf.Lerp(
                minSegments,
                maximumSegments,
                progress
            )
        );

        // During a single attempt, segments only increase.
        if (desiredSegments <= activeSegments)
            return;

        Vector3[] newPoints =
            new Vector3[desiredSegments + 1];

        Vector3[] newPrevious =
            new Vector3[desiredSegments + 1];

        // Resample the existing curved wire.
        // This avoids snapping back to a straight line.
        for (int i = 0; i <= desiredSegments; i++)
        {
            float oldIndex =
                (float)i / desiredSegments * activeSegments;

            int a = Mathf.FloorToInt(oldIndex);
            int b = Mathf.Min(a + 1, activeSegments);

            float t = oldIndex - a;

            newPoints[i] = Vector3.Lerp(
                points[a],
                points[b],
                t
            );

            newPrevious[i] = Vector3.Lerp(
                previousPoints[a],
                previousPoints[b],
                t
            );
        }

        points = newPoints;
        previousPoints = newPrevious;

        activeSegments = desiredSegments;
        lineRenderer.positionCount = activeSegments + 1;
    }

    public void SetMaxWireLength(float length)
    {
        maxWireLength = length;
    }

    private void SimulateWire()
    {
        float dt = Time.fixedDeltaTime;

        for (int i = 1; i < activeSegments; i++)
        {
            Vector3 velocity =
                (points[i] - previousPoints[i]) * damping;

            previousPoints[i] = points[i];

            points[i] += velocity;
            points[i] += Vector3.down * gravity * dt * dt;
        }

        float segmentLength =
            currentWireLength / activeSegments;

        for (int j = 0; j < iterations; j++)
        {
            points[0] = startAnchor.position;
            points[activeSegments] = plug.position;

            for (int i = 0; i < activeSegments; i++)
            {
                Vector3 delta =
                    points[i + 1] - points[i];

                float distance = delta.magnitude;

                if (distance < 0.0001f)
                    continue;

                Vector3 correction = delta *
                    ((distance - segmentLength) / distance);

                if (i == 0)
                {
                    points[i + 1] -= correction;
                }
                else if (i + 1 == activeSegments)
                {
                    points[i] += correction;
                }
                else
                {
                    points[i] += correction * 0.5f;
                    points[i + 1] -= correction * 0.5f;
                }
            }
        }

        points[0] = startAnchor.position;
        points[activeSegments] = plug.position;
    }

    private void ApplyTension(float distance)
    {
        float slack = currentWireLength - distance;

        float tension = Mathf.Clamp01(
            1f - slack / Mathf.Max(tautDistance, 0.001f)
        );

        if (tension <= 0f)
            return;

        float strength = tension * tautStrength;

        for (int i = 1; i < activeSegments; i++)
        {
            float t = (float)i / activeSegments;

            Vector3 targetPosition = Vector3.Lerp(
                startAnchor.position,
                plug.position,
                t
            );

            Vector3 correction =
                (targetPosition - points[i]) * strength;

            points[i] += correction;
            previousPoints[i] += correction;
        }
    }

    public void SetDragging(bool dragging)
    {
        isDragging = dragging;
    }

    private void LateUpdate()
    {
        if (!isExtended || lineRenderer == null)
            return;

        lineRenderer.SetPositions(points);
    }

    public void ResetWire()
    {
        if (startAnchor == null || plug == null)
            return;

        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        plug.position = startAnchor.position;

        currentWireLength = 0f;
        isExtended = false;
        isDragging = false;

        activeSegments = Mathf.Clamp(
            minSegments, 2, Mathf.Max(2, segments)
        );

        points = new Vector3[activeSegments + 1];
        previousPoints = new Vector3[activeSegments + 1];

        for (int i = 0; i <= activeSegments; i++)
        {
            points[i] = startAnchor.position;
            previousPoints[i] = startAnchor.position;
        }

        lineRenderer.positionCount = activeSegments + 1;
        lineRenderer.enabled = false;
    }

    public void ResetForPuzzle()
    {
        ResetWire();
    }

#if UNITY_EDITOR
    [ContextMenu("DEBUG / Reset Wire")]
    private void DebugResetWire()
    {
        ResetWire();
    }
#endif
}