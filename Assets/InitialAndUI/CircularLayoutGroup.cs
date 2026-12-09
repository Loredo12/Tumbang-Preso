using UnityEngine;

[ExecuteAlways]
public class CircularLayoutGroup : MonoBehaviour
{
    public float radius = 250f;

    void Update()
    {
        int childCount = transform.childCount;
        if (childCount == 0) return;

        for (int i = 0; i < childCount; i++)
        {
            Transform child = transform.GetChild(i);
            float angle = i * (360f / childCount) * Mathf.Deg2Rad;

            // Calculate X and Y positions using trigonometry
            float x = Mathf.Cos(angle) * radius;
            float y = Mathf.Sin(angle) * radius;

            // Position the seat relative to the container center
            RectTransform rectTransform = child as RectTransform;
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = new Vector2(x, y);
            }
        }
    }
}
