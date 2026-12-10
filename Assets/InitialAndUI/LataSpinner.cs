using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class LataSpinner : MonoBehaviour
{
    [Header("References")]
    public Transform playerSeatsContainer; // Drag PlayerSeatsContainer here
    public Transform lataTopPoint;         // Drag LataTopPoint child object here (at the top edge)
    public Button hostSpinButton;          // Drag HostSpinButton here

    [Header("Physics Settings")]
    public float minInitialSpeed = 1500f;   
    public float maxInitialSpeed = 2500f;   
    public float friction = 500f;           
    public Color highlightColor = Color.yellow; 

    private bool isSpinning = false;
    private Image[] seatImages;
    private Color[] originalColors;
    private int lastHighlightedIndex = -1;

    void Start()
    {
        CacheSeatImages();
    }

    private void CacheSeatImages()
    {
        if (playerSeatsContainer == null) return;

        int count = playerSeatsContainer.childCount;
        seatImages = new Image[count];
        originalColors = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Transform seat = playerSeatsContainer.GetChild(i);
            Image img = seat.GetComponent<Image>();
            if (img != null)
            {
                seatImages[i] = img;
                originalColors[i] = img.color;
            }
        }
    }

    public void StartSpin()
    {
        if (isSpinning) return;
        StartCoroutine(LaserPointerSpinRoutine());
    }

    private IEnumerator LaserPointerSpinRoutine()
    {
        isSpinning = true;
        if (hostSpinButton != null) hostSpinButton.interactable = false;

        CacheSeatImages();
        ResetAllSeatColors();

        if (playerSeatsContainer == null || lataTopPoint == null)
        {
            isSpinning = false;
            if (hostSpinButton != null) hostSpinButton.interactable = true;
            yield break;
        }

        int totalSeats = playerSeatsContainer.childCount;
        if (totalSeats == 0)
        {
            isSpinning = false;
            if (hostSpinButton != null) hostSpinButton.interactable = true;
            yield break;
        }

        float currentSpeed = Random.Range(minInitialSpeed, maxInitialSpeed);
        float currentZ = transform.eulerAngles.z;

        // Pure physics friction loop (No timers)
        while (currentSpeed > 0f)
        {
            currentSpeed -= friction * Time.deltaTime;
            if (currentSpeed < 0f) currentSpeed = 0f;

            // Rotate CLOCKWISE
            currentZ -= currentSpeed * Time.deltaTime;
            transform.rotation = Quaternion.Euler(0, 0, currentZ);

            // --- LASER POINTER SWEEP CHECK ---
            int pointedIndex = GetLaserHitSeatIndex();

            if (pointedIndex != -1 && pointedIndex != lastHighlightedIndex)
            {
                ResetAllSeatColors();
                HighlightSeat(pointedIndex, highlightColor);
                lastHighlightedIndex = pointedIndex;
            }

            yield return null;
        }

        // Naturally stopped - whatever the laser is pointing at right now wins!
        int winningIndex = GetLaserHitSeatIndex();
        ResetAllSeatColors();

        if (winningIndex != -1)
        {
            yield return StartCoroutine(BlinkTayaSeat(winningIndex, 3, 0.2f));
            Debug.Log("LASER TARGET WINNER LOCKED AT SEAT INDEX: " + winningIndex);
        }

        isSpinning = false;
        if (hostSpinButton != null) hostSpinButton.interactable = true;
    }

    private int GetLaserHitSeatIndex()
    {
        if (playerSeatsContainer == null || lataTopPoint == null) return -1;

        int totalSeats = playerSeatsContainer.childCount;
        
        // Calculate the laser beam direction from the center of the lata through LataTopPoint
        Vector2 centerPos = transform.position;
        Vector2 laserDir = ((Vector2)lataTopPoint.position - centerPos).normalized;

        // Convert the laser direction into an angle (0 to 360 degrees)
        float laserAngle = Mathf.Atan2(laserDir.y, laserDir.x) * Mathf.Rad2Deg;
        if (laserAngle < 0f) laserAngle += 360f;

        // Divide the circle evenly into "slices" for each seat (like a pie chart)
        // Each seat owns a slice of 360 / totalSeats degrees
        float degreesPerSeat = 360f / totalSeats;

        int closestIndex = -1;
        float minDiff = float.MaxValue;

        for (int i = 0; i < totalSeats; i++)
        {
            Transform seat = playerSeatsContainer.GetChild(i);
            
            // Calculate the angle of this specific seat relative to the lata center
            Vector2 seatDir = ((Vector2)seat.position - centerPos).normalized;
            float seatAngle = Mathf.Atan2(seatDir.y, seatDir.x) * Mathf.Rad2Deg;
            if (seatAngle < 0f) seatAngle += 360f;

            // Find the shortest angular distance between the laser beam and this seat's center angle
            float diff = Mathf.Abs(Mathf.DeltaAngle(laserAngle, seatAngle));

            // If the laser is inside this seat's pie slice sector, it's a hit!
            if (diff < minDiff)
            {
                minDiff = diff;
                closestIndex = i;
            }
        }

        // Optional safety: ensure it's actually within the seat's valid sector slice
        if (minDiff <= degreesPerSeat * 0.6f)
        {
            return closestIndex;
        }

        return -1;
    }

    private void HighlightSeat(int index, Color col)
    {
        if (seatImages != null && index >= 0 && index < seatImages.Length && seatImages[index] != null)
        {
            seatImages[index].color = col;
        }
    }

    private void ResetAllSeatColors()
    {
        if (seatImages == null) return;
        for (int i = 0; i < seatImages.Length; i++)
        {
            if (seatImages[i] != null)
            {
                seatImages[i].color = originalColors[i];
            }
        }
    }

    private IEnumerator BlinkTayaSeat(int seatIndex, int blinkCount, float blinkInterval)
    {
        if (seatImages == null || seatIndex < 0 || seatIndex >= seatImages.Length) yield break;

        Image tayaImg = seatImages[seatIndex];
        Color original = originalColors[seatIndex];

        for (int i = 0; i < blinkCount; i++)
        {
            tayaImg.color = highlightColor; 
            yield return new WaitForSeconds(blinkInterval);
            tayaImg.color = original;       
            yield return new WaitForSeconds(blinkInterval);
        }

        tayaImg.color = highlightColor;
    }
}