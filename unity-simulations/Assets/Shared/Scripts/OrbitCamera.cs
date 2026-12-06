using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;


public class OrbitCamera : MonoBehaviour {
    // set by components that use the pointer themselves (AssemblyMode: a part is grabbed, its editor test panel);
    // true = this press is theirs. Checked once at the press, like the UI test.
    public static Func<bool> BlockOrbit;

    [Header("Target")]
    [SerializeField] private Transform target;                                          // Gyroscope
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, -0.03f, 0f);        // look slightly below the pivot

    [Header("Start view")]
    [SerializeField] private float yaw = 0f;                                            // deg
    [SerializeField] private float pitch = 20f;                                         // deg
    [SerializeField] private float distance = 0.5f;                                     // m

    [Header("Limits")]
    [SerializeField] private float minPitch = -10f, maxPitch = 85f;
    [SerializeField] private float minDistance = 0.35f, maxDistance = 1.35f;

    [Header("Feel")]
    [SerializeField] private float rotateSpeed = 0.25f;                                 // deg per pixel of mouse movement
    [SerializeField] private float zoomStep = 1.1f;                                     // factor per scroll notch
    [SerializeField] private float smoothTime = 0.08f;                                  // s

    // smoothed values that are actually used for the camera
    private float currentYaw, currentPitch, currentDistance;
    private Vector3 currentOffset;
    private float yawVel, pitchVel, distanceVel;                                        // SmoothDamp needs these
    private Vector3 offsetVel;
    private bool dragging;
    private float startYaw, startPitch, startDistance;                                 // the scene's view, for ResetView
    private Vector3 startOffset;
    private int touchCount;                                                             // fingers down in the last frame
    private bool touchOrbit;                                                            // this one-finger gesture orbits
    private Vector2 lastTouch;                                                          // px
    private float lastSpread;                                                           // px between two fingers
    private Camera cam;
    // Pan mode (Carlo, 2026-12-06, the Galton-Brett's close views: a flat apparatus seen up close): a drag slides the
    // view over the apparatus instead of orbiting about one point, so after zooming in every part can be reached. The
    // target offset stays inside a box. Any SetView ends it; a SetPan right after SetView starts it for that view.
    private bool panning;
    private Vector3 panMin, panMax;


    private bool PointerOverUI() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();


    // a prepared view (AssemblyMode: oblique, side, top); the camera glides there like after a drag
    public void SetView(float yaw, float pitch, float distance, Vector3 offset) {
        this.yaw = yaw;
        this.pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        this.distance = Mathf.Clamp(distance, minDistance, maxDistance);
        targetOffset = offset;
        panning = false;
    }


    // drags pan from now on (until the next SetView); min/max bound the target offset, per axis (world, m)
    public void SetPan(Vector3 min, Vector3 max) {
        panning = true;
        panMin = Vector3.Min(min, max);
        panMax = Vector3.Max(min, max);
        targetOffset = Vector3.Max(panMin, Vector3.Min(panMax, targetOffset));
    }

    public bool Panning => panning;


    // the content follows the pointer: a pixel is the width of one pixel at the target's distance
    private void Pan(Vector2 deltaPixels) {
        float fov = cam != null ? cam.fieldOfView : 30f;
        float perPixel = 2f * currentDistance * Mathf.Tan(0.5f * fov * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 offset = targetOffset - rot * new Vector3(deltaPixels.x, deltaPixels.y, 0f) * perPixel;
        targetOffset = Vector3.Max(panMin, Vector3.Min(panMax, offset));
    }


    // back to the view the scene starts with
    public void ResetView() => SetView(startYaw, startPitch, startDistance, startOffset);



    // in Awake, before anyone's Start can call SetView
    void Awake() {
        startYaw = yaw;
        startPitch = pitch;
        startDistance = distance;
        startOffset = targetOffset;
        cam = GetComponent<Camera>();
    }


    void Start() {
        currentYaw = yaw;
        currentPitch = pitch;
        currentDistance = distance;
        currentOffset = targetOffset;
    }


    void Update() {
        if (UpdateTouch()) {
            return;                                                                     // fingers have the camera this frame
        }

        Mouse mouse = Mouse.current;
        if (mouse == null) {
            return;                                                                     // e.g. a device without mouse
        }

        // start / end of a drag
        if (mouse.leftButton.wasPressedThisFrame) {
            dragging = !PointerOverUI() && !(BlockOrbit != null && BlockOrbit());       // decided ONCE at the start of the drag
        }
        if (mouse.leftButton.wasReleasedThisFrame) {
            dragging = false;
        }

        // rotate while dragging (or slide the view in pan mode)
        if (dragging && panning) {
            Pan(mouse.delta.ReadValue());
        } else if (dragging) {
            Vector2 delta = mouse.delta.ReadValue();                                    // Vector2, pixels moved since last frame
            yaw += delta.x * rotateSpeed;
            pitch += delta.y * rotateSpeed;                                             // moving the mouse up should look from higher up — check the sign!
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        // zoom (only when not over UI)
        float scroll = mouse.scroll.ReadValue().y;
        if (scroll != 0 && !PointerOverUI()) {
            distance = scroll > 0 ? distance / zoomStep : distance * zoomStep;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            
        }
    }


    // Touch (phones, tablets, touch screens in the lecture hall): one finger orbits like the mouse drag, two fingers
    // pinch to zoom. Positions instead of deltas, so a change in the number of fingers never makes the view jump: each
    // change starts a new gesture from where the fingers are. Returns true while fingers are down.
    private bool UpdateTouch() {
        Touchscreen screen = Touchscreen.current;
        if (screen == null) {
            return false;
        }

        int count = 0;
        Vector2 first = default, second = default;
        foreach (var touch in screen.touches) {
            if (!touch.press.isPressed) {
                continue;
            }
            if (count == 0) first = touch.position.ReadValue();
            else if (count == 1) second = touch.position.ReadValue();
            count++;
        }

        bool sameGesture = count == touchCount;
        touchCount = count;
        if (count == 0) {
            return false;
        }

        if (count == 1) {
            if (!sameGesture) {
                touchOrbit = !PointerOverUI() && !(BlockOrbit != null && BlockOrbit());     // decided ONCE, as for the mouse
            } else if (touchOrbit && panning) {
                Pan(first - lastTouch);
            } else if (touchOrbit) {
                Vector2 delta = first - lastTouch;
                yaw += delta.x * rotateSpeed;
                pitch = Mathf.Clamp(pitch + delta.y * rotateSpeed, minPitch, maxPitch);
            }
            lastTouch = first;
        } else {
            float spread = Vector2.Distance(first, second);
            if (sameGesture && lastSpread > 1f && spread > 1f) {
                distance = Mathf.Clamp(distance * lastSpread / spread, minDistance, maxDistance);   // apart = closer
            }
            lastSpread = spread;
        }
        return true;
    }


    // runs after all Update() calls of the frame
    void LateUpdate() {
        // current values = SmoothDamp(current, target, ...)
        currentYaw = Mathf.SmoothDampAngle(currentYaw, yaw, ref yawVel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        currentPitch = Mathf.SmoothDamp(currentPitch, pitch, ref pitchVel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        currentDistance = Mathf.SmoothDamp(currentDistance, distance, ref distanceVel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        currentOffset = Vector3.SmoothDamp(currentOffset, targetOffset, ref offsetVel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

        Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0);
        Vector3 pos = target.position + currentOffset + rot * new Vector3(0f, 0f, -currentDistance);
        transform.SetPositionAndRotation(pos, rot);
    }
}