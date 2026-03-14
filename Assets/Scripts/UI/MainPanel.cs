using UnityEngine;

namespace ClosedPathMeshGeneration.UI
{
    public class MainPanel : MonoBehaviour
    {
        private static MainPanel instance;

        public static MainPanel GetInstance()
        {
            if (instance != null)
            {
                return instance;
            }

            instance = FindObjectOfType<MainPanel>();
            if (instance == null)
            {
                Debug.LogError("MainPanel.GetInstance: scene has no MainPanel instance.");
            }

            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogError("MainPanel only allows one instance, duplicate will be destroyed.");
                Destroy(gameObject);
                return;
            }

            instance = this;
        }
    }
}
