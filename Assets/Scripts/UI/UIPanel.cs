using UnityEngine;
using UnityEngine.UI;

namespace ClosedPathMeshGeneration.UI
{
    public class UIPanel : MonoBehaviour
    {
        [SerializeField] private Button startDrawButton;
        [SerializeField] private Button endDrawButton;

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
    }
}
