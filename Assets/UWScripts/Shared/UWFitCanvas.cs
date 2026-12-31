using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>Keeps a classic 320x200 canvas fitted as UWUiFit says, every frame - the window
    /// can be dragged and the 4:3 proportion blends while the help window opens. Runs before the
    /// scaler reads its settings.</summary>
    [DefaultExecutionOrder(UWUpdateOrder.FitCanvas)]
    [RequireComponent(typeof(CanvasScaler))]
    public class UWFitCanvas : MonoBehaviour
    {
        private CanvasScaler _scaler;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            UWUiFit.Apply(_scaler);
        }

        private void Update()
        {
            UWUiFit.Apply(_scaler);
        }
    }
}
