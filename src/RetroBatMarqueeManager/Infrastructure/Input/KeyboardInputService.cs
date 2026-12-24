using System;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using RetroBatMarqueeManager.Core.Interfaces;

namespace RetroBatMarqueeManager.Infrastructure.Input
{
    public class KeyboardInputService : IInputService
    {
        private readonly ILogger<KeyboardInputService> _logger;
        
        public event Action<int, int, bool>? OnMoveCommand;
        public event Action<double, bool>? OnScaleCommand;
        public event Action? OnVideoAdjustmentMode; // EN: Ctrl+V to enter video adjustment mode / FR: Ctrl+V pour entrer en mode ajustement vidéo
        public event Action? OnTogglePlayback;
        public event Action? OnTrimStart;
        public event Action? OnTrimEnd;
        public event Action? OnDiscardScrape;
        public event Action? OnDeleteLogo;
        public event Action? OnToggleEffects;
        public event Action? OnToggleDepth;
        private bool _was3Down = false;
        private bool _wasEDown = false;
        public event Action? OnCycleFit;
        private bool _wasFDown = false;
        private bool _wasDDown = false;
        private bool _wasRDown = false;

        // Detection rate limiter (Debounce)
        private DateTime _lastInputTime = DateTime.MinValue;
        private readonly TimeSpan _inputDelay = TimeSpan.FromMilliseconds(20); // 20ms delay = 50 updates/sec

        // Key States for One-Shot triggers
        private bool _wasPDown = false;
        private bool _wasIDown = false;
        private bool _wasODown = false;

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt key
        private const int VK_SHIFT = 0x10; // Shift key
        
        // Custom Mapping: H(Left), J(Down), K(Right), U(Up)
        private const int VK_H = 0x48; // Left
        private const int VK_J = 0x4A; // Down
        private const int VK_K = 0x4B; // Right
        private const int VK_U = 0x55; // Up
        private const int VK_N = 0x4E; // Zoom
        private const int VK_B = 0x42; // Dezoom
        private const int VK_V = 0x56; // Video adjustment mode

        public KeyboardInputService(ILogger<KeyboardInputService> logger)
        {
            _logger = logger;
        }

        public void Update()
        {
            // Check limits first to avoid CPU spam if keys are held
            if ((DateTime.Now - _lastInputTime) < _inputDelay) return;

            // Check Modifiers (Ctrl OR Alt must be held)
            bool ctrlPressed = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
            bool altPressed = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
            bool shiftPressed = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

            // EN: Ctrl+Shift+R = reject the scraped hero/logo of the current game (one-shot).
            // FR: Ctrl+Shift+R = rejeter le hero/logo scrapé du jeu courant (une seule fois).
            bool isRDown = (GetAsyncKeyState(0x52) & 0x8000) != 0; // VK_R
            if (ctrlPressed && shiftPressed && !altPressed && isRDown && !_wasRDown)
            {
                OnDiscardScrape?.Invoke();
                _lastInputTime = DateTime.Now;
            }
            _wasRDown = isRDown;

            // EN: Ctrl+D = remove (toggle) the logo drawn on top of the background (one-shot).
            bool isDDown = (GetAsyncKeyState(0x44) & 0x8000) != 0; // VK_D
            if (ctrlPressed && !altPressed && !shiftPressed && isDDown && !_wasDDown)
            {
                OnDeleteLogo?.Invoke();
                _lastInputTime = DateTime.Now;
            }
            _wasDDown = isDDown;

            // EN: Ctrl+F = cycle the background fit (width/cover/stretch/contain) for the current game (one-shot).
            bool isFDown = (GetAsyncKeyState(0x46) & 0x8000) != 0; // VK_F
            if (ctrlPressed && !altPressed && !shiftPressed && isFDown && !_wasFDown)
            {
                OnCycleFit?.Invoke();
                _lastInputTime = DateTime.Now;
            }
            _wasFDown = isFDown;

            // EN: Ctrl+E = animated effects (stars / moon / fire) on or off for the current game (one-shot).
            bool isEDown = (GetAsyncKeyState(0x45) & 0x8000) != 0; // VK_E
            if (ctrlPressed && !altPressed && !shiftPressed && isEDown && !_wasEDown)
            {
                OnToggleEffects?.Invoke();
                _lastInputTime = DateTime.Now;
            }
            _wasEDown = isEDown;

            // EN: Ctrl+3 = 3D depth effect on or off for the current game (one-shot).
            bool is3Down = (GetAsyncKeyState(0x33) & 0x8000) != 0 || (GetAsyncKeyState(0x63) & 0x8000) != 0; // VK_3 / numpad 3
            if (ctrlPressed && !altPressed && !shiftPressed && is3Down && !_was3Down)
            {
                OnToggleDepth?.Invoke();
                _lastInputTime = DateTime.Now;
            }
            _was3Down = is3Down;
            
            // EN: Check Ctrl+V for video adjustment mode (before other checks)
            // FR: Vérifier Ctrl+V pour mode ajustement vidéo (avant autres vérifications)
            if (ctrlPressed && !altPressed && !shiftPressed && (GetAsyncKeyState(VK_V) & 0x8000) != 0)
            {
                OnVideoAdjustmentMode?.Invoke();
                _lastInputTime = DateTime.Now;
                return; // Exit to avoid triggering other commands
            }
            
            if (!ctrlPressed && !altPressed) return;
            
            // Avoid conflict if both pressed? Prioritize Alt? Or treat as Alt?
            // User: "touche hotkey alt" -> imply separate function.
            // If both are pressed, we might trigger both?
            // Let's pass 'altPressed' as the flag. If ctrl+alt, it counts as logo move (Alt).

            int dx = 0;
            int dy = 0;
            int step = shiftPressed ? 50 : 5; // Shift = Turbo (50px), Normal = Precision (5px)

            if ((GetAsyncKeyState(VK_H) & 0x8000) != 0) dx -= step;
            if ((GetAsyncKeyState(VK_K) & 0x8000) != 0) dx += step;
            if ((GetAsyncKeyState(VK_U) & 0x8000) != 0) dy -= step;
            if ((GetAsyncKeyState(VK_J) & 0x8000) != 0) dy += step;

            if (dx != 0 || dy != 0)
            {
                OnMoveCommand?.Invoke(dx, dy, altPressed);
                _lastInputTime = DateTime.Now;
                // _logger.LogTrace($"Input Detected: dx={dx}, dy={dy}, alt={altPressed}");
            }

            // Check Zoom/Dezoom (CTRL+N, CTRL+B, ALT+N, ALT+B)
            double scaleDelta = 0.0;
            if ((GetAsyncKeyState(VK_N) & 0x8000) != 0) scaleDelta = 0.1; // Zoom
            if ((GetAsyncKeyState(VK_B) & 0x8000) != 0) scaleDelta = -0.1; // Dezoom

            if (scaleDelta != 0.0)
            {
                OnScaleCommand?.Invoke(scaleDelta, altPressed);
                _lastInputTime = DateTime.Now;
                // _logger.LogTrace($"Scale Input Detected: delta={scaleDelta}, alt={altPressed}");
            }

            // Video Trimming Shortcuts
            // Only trigger if CTRL is held (and not Alt/Shift preferably, similar to VideoMode)
            // EN: Ctrl+I (also Ctrl+Shift+I): image picker / trim start (one-shot).
            if (ctrlPressed && !altPressed)
            {
                bool isIDown = (GetAsyncKeyState(0x49) & 0x8000) != 0; // VK_I
                if (isIDown && !_wasIDown)
                {
                    OnTrimStart?.Invoke();
                    _lastInputTime = DateTime.Now;
                }
                _wasIDown = isIDown;
            }
            else
            {
                _wasIDown = (GetAsyncKeyState(0x49) & 0x8000) != 0;
            }

            if (ctrlPressed && !altPressed && !shiftPressed)
            {
                // Ctrl+P: Toggle Playback (One-Shot)
                bool isPDown = (GetAsyncKeyState(0x50) & 0x8000) != 0; // VK_P
                if (isPDown && !_wasPDown)
                {
                    OnTogglePlayback?.Invoke();
                    _lastInputTime = DateTime.Now;
                }
                _wasPDown = isPDown;
                
                // Ctrl+O: Trim End (One-Shot)
                bool isODown = (GetAsyncKeyState(0x4F) & 0x8000) != 0; // VK_O
                if (isODown && !_wasODown)
                {
                    OnTrimEnd?.Invoke();
                    _lastInputTime = DateTime.Now;
                }
                _wasODown = isODown;
            }
            else
            {
                // Reset states if CTRL is released to prevent getting stuck
                // Actually, we should track key up even if Ctrl is held, which we do above.
                // But if Ctrl is released while P is held, we should probably reset state to allow re-trigger if Ctrl pressed again?
                // For safety, if Ctrl is NOT pressed, we can assume 'Hotkeys' are not down in a valid combo.
                // But better to simply respect the key physical state:
                _wasPDown = (GetAsyncKeyState(0x50) & 0x8000) != 0;
                _wasODown = (GetAsyncKeyState(0x4F) & 0x8000) != 0;
            }
        }
    }
}
