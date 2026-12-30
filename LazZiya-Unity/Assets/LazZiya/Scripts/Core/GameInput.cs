using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// What the player wants right now. The touch controls write into it; keys and mouse are read here,
    /// so the game can be played in the editor as well.
    /// </summary>
    public sealed class GameInput
    {
        /// <summary>True on phones and in the editor's device simulator.</summary>
        public readonly bool Touch = UnityEngine.Device.Application.isMobilePlatform;

        // touch controls
        public Vector2 Stick;             // right, forward; length up to 1
        public bool StickRun;
        public bool FireButton, AimToggle, HandbrakeButton;
        public float Gas, Brake;

        // looking around, collected in layout pixels: right and down positive
        float lookX, lookY;

        // keys and mouse
        Vector2 keys;
        bool shift, space, mouseFire, mouseAim;
        bool cursorWanted;

        public bool Fire => FireButton || mouseFire;
        public bool Aim => AimToggle || mouseAim;
        public bool Run => StickRun || shift;
        public bool Handbrake => HandbrakeButton || space;

        /// <summary>Walking direction: keys win over the stick.</summary>
        public Vector2 Move => new Vector2(keys.x != 0f ? keys.x : Stick.x, keys.y != 0f ? keys.y : Stick.y);

        /// <summary>Steering -1..1, right positive. A small stick movement is already a full turn.</summary>
        public float Steering => keys.x != 0f ? keys.x : Mathf.Clamp(Stick.x * 1.25f, -1f, 1f);

        /// <summary>Throttle -1..1.</summary>
        public float Throttle
        {
            get
            {
                float pedals = Gas - Brake;
                return pedals != 0f ? pedals : keys.y;
            }
        }

        public void AddLook(float right, float down)
        {
            lookX += right;
            lookY += down;
        }

        /// <summary>Returns the collected look movement once.</summary>
        public bool TakeLook(out float right, out float down)
        {
            right = lookX;
            down = lookY;
            lookX = lookY = 0f;
            return right != 0f || down != 0f;
        }

        /// <summary>Reads keys and mouse. <paramref name="pixels"/> is the number of screen pixels per layout pixel.</summary>
        public void Poll(bool playing, float pixels)
        {
            if (!playing)
            {
                ReleaseKeys();
                return;
            }
            keys.x = Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow);
            keys.y = Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow);
            shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            space = Input.GetKey(KeyCode.Space);
            if (Touch) return;

            if (!Locked && Input.GetMouseButtonDown(0)) SetCursor(true);
            mouseFire = Input.GetMouseButton(0);
            mouseAim = Input.GetMouseButton(1);
            Vector3 move = Input.mousePositionDelta;
            AddLook(move.x / pixels, -move.y / pixels);
        }

        static float Axis(KeyCode plus, KeyCode plusAlt, KeyCode minus, KeyCode minusAlt) =>
            (Input.GetKey(plus) || Input.GetKey(plusAlt) ? 1f : 0f) - (Input.GetKey(minus) || Input.GetKey(minusAlt) ? 1f : 0f);

        static bool Locked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>Hides the mouse pointer while playing at a desk.</summary>
        public void SetCursor(bool locked)
        {
            cursorWanted = locked;
            if (Touch) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>True once when the pointer was freed from outside, for example with Escape in the editor.</summary>
        public bool CursorLost()
        {
            if (Touch || !cursorWanted || Locked) return false;
            cursorWanted = false;
            return true;
        }

        void ReleaseKeys()
        {
            keys = Vector2.zero;
            shift = space = mouseFire = mouseAim = false;
        }

        /// <summary>Lets go of everything, for pauses and when the app loses focus.</summary>
        public void ReleaseAll()
        {
            ReleaseKeys();
            Stick = Vector2.zero;
            StickRun = FireButton = HandbrakeButton = false;
            Gas = Brake = 0f;
            lookX = lookY = 0f;
        }
    }
}
