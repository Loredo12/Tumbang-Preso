using UnityEngine;

public class PlayerMovement2D : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public Rigidbody2D rb;

    private Vector2 movement;

    void Update()
    {
        // 1. Get keyboard input (WASD or Arrow keys)
        float hInput = Input.GetAxisRaw("Horizontal");
        float vInput = Input.GetAxisRaw("Vertical");

        // 2. Normalize so diagonal movement isn't faster
        movement = new Vector2(hInput, vInput).normalized;
    }

    void FixedUpdate()
    {
        // 3. Move smoothly using physics
        rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
    }
}
