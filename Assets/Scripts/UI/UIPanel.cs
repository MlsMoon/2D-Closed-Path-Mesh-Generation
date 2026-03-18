using UnityEngine;
using UnityEngine.UI;

namespace ClosedPathMeshGeneration.UI
{
    public class UIPanel : MonoBehaviour
    {
        [SerializeField] private Button startDrawButton;
        [SerializeField] private Button endDrawButton;
        [SerializeField] private Button clearDrawButton;

        private void Awake()
        {
            if (startDrawButton != null)
            {
                startDrawButton.onClick.AddListener(OnStartDrawClicked);
            }

            if (endDrawButton != null)
            {
                endDrawButton.onClick.AddListener(OnEndDrawClicked);
            }

            if (clearDrawButton != null)
            {
                clearDrawButton.onClick.AddListener(OnClearDrawClicked);
            }
        }

        private void OnDestroy()
        {
            if (startDrawButton != null)
            {
                startDrawButton.onClick.RemoveListener(OnStartDrawClicked);
            }

            if (endDrawButton != null)
            {
                endDrawButton.onClick.RemoveListener(OnEndDrawClicked);
            }

            if (clearDrawButton != null)
            {
                clearDrawButton.onClick.RemoveListener(OnClearDrawClicked);
            }
        }

        private void OnStartDrawClicked()
        {
            Main main = Main.GetInstance();
            if (main == null)
            {
                Debug.LogError("UIPanel: Main instance is not found.");
                return;
            }

            main.GetUserDrawHandler().StartDraw();
        }

        private void OnEndDrawClicked()
        {
            Main main = Main.GetInstance();
            if (main == null)
            {
                Debug.LogError("UIPanel: Main instance is not found.");
                return;
            }

            main.GetUserDrawHandler().EndDraw();
        }

        private void OnClearDrawClicked()
        {
            Main main = Main.GetInstance();
            if (main == null)
            {
                Debug.LogError("UIPanel: Main instance is not found.");
                return;
            }

            main.GetUserDrawHandler().ClearDraw();
        }
    }
}
