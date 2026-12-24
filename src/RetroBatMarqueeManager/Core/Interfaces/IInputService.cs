using System;

namespace RetroBatMarqueeManager.Core.Interfaces
{
    public interface IInputService
    {
        void Update();
        event Action<int, int, bool> OnMoveCommand; // deltaX, deltaY, isAlt
        event Action<double, bool> OnScaleCommand; // scaleDelta, isAlt
        event Action OnVideoAdjustmentMode; // EN: Ctrl+V video adjustment / FR: Ctrl+V ajustement vidéo
        event Action OnTogglePlayback; // EN: Ctrl+P toggle playback / FR: Ctrl+P basculer lecture
        event Action OnTrimStart; // EN: Ctrl+I set start time / FR: Ctrl+I définir début
        event Action OnToggleEffects; // EN: Ctrl+E animated effects on/off for current game
        event Action OnCycleFit;     // EN: Ctrl+F cycle background fit for current game
        event Action OnToggleDepth;  // EN: Ctrl+3 3D depth effect on/off for the current game
        event Action OnDeleteLogo;   // EN: Ctrl+D remove (toggle) the logo drawn on top / FR: Ctrl+D retirer le logo superposé
        event Action OnDiscardScrape; // EN: Ctrl+Shift+R discard scraped hero/logo of current game / FR: Ctrl+Shift+R rejeter le hero/logo scrapé
        event Action OnTrimEnd; // EN: Ctrl+O set end time / FR: Ctrl+O définir fin
    }
}
