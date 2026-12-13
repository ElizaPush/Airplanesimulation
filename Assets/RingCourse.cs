using UnityEngine;

public class RingCourse : MonoBehaviour
{
    //позиции относительно старта
    public Vector3[] ringPositions =
    {
        //new Vector3(0f, 30f, 400f),
        //new Vector3(0f, 50f, 650f),
        //new Vector3(60f, 70f, 900f),
        //new Vector3(160f, 80f, 1100f),
        //new Vector3(300f, 80f, 1250f)
        new Vector3(0f, 30f, 400f),
        new Vector3(0f, 45f, 650f),
        new Vector3(0f, 35f, 900f),
        new Vector3(0f, 55f, 1150f),
        new Vector3(0f, 40f, 1400f)
    };
    public float radius = 15f;

    public int passed;
    public float time;
    public int Total => rings.Length;

    private Transform[] rings = new Transform[0];
    private Vector3 previousPosition;
    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.position;
        previousPosition = startPosition;
        Quaternion startHeading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Material material = new Material(Shader.Find("Sprites/Default"));

        rings = new Transform[ringPositions.Length];
        Vector3 last = startPosition;

        for (int i = 0; i < ringPositions.Length; i++)
        {
            Vector3 position = startPosition + startHeading * ringPositions[i];
            Vector3 direction = position - last;
            direction.y = 0f;
            last = position;

            GameObject ring = new GameObject("Ring " + (i + 1));
            ring.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));

            LineRenderer line = ring.AddComponent<LineRenderer>();
            line.material = material;
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = 1.5f;
            line.positionCount = 40;

            for (int p = 0; p < 40; p++)
            {
                float a = p / 40f * Mathf.PI * 2f;
                line.SetPosition(p, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
            }

            rings[i] = ring.transform;
        }

        Highlight();
    }

    private void FixedUpdate()
    {
        Vector3 position = transform.position;

        if (passed < Total)
        {
            // Таймер идёт после начала движения
            if (time > 0f || Vector3.Distance(position, startPosition) > 1f)
                time += Time.fixedDeltaTime;

            // Пересекли плоскость кольца внутри радиуса
            Transform ring = rings[passed];
            Vector3 before = ring.InverseTransformPoint(previousPosition);
            Vector3 now = ring.InverseTransformPoint(position);

            if (before.z < 0f && now.z >= 0f && new Vector2(now.x, now.y).magnitude <= radius)
            {
                passed++;
                Highlight();
            }
        }

        previousPosition = position;
    }

    // Желтое - следующее, зелёные - пройденные, белые - остальные
    private void Highlight()
    {
        for (int i = 0; i < Total; i++)
        {
            Color color = i < passed ? Color.green : i == passed ? Color.yellow : Color.white;
            LineRenderer line = rings[i].GetComponent<LineRenderer>();
            line.startColor = color;
            line.endColor = color;
        }
    }
}
