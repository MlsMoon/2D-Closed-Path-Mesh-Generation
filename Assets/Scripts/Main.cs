using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosedPathMeshGeneration.UI
{
    [System.Serializable]
    public class DomainMeshVisualSettings
    {
        public Material domainEffectMaterial;
        public GameObject edgeParticlePrefab;
        public bool enableEdgeParticles = false;
        public Material edgeParticleMaterial;
        public Color edgeParticleStartColor1 = Color.white;
        public Color edgeParticleStartColor2 = Color.white;
        public int sortingOrder;
    }

    public class Main : MonoBehaviour
    {
        [SerializeField] private string imageSpriteResourcePath = "UI/DrawPoint";
        [SerializeField] private Vector2 imageSize = new Vector2(24f, 24f);
        [SerializeField] private DomainMeshVisualSettings domainMeshVisualSettings = new DomainMeshVisualSettings();

        private static Main instance;
        private UserDrawHandler userDrawHandler;
        private MeshGenHandler meshGenHandler;
        private InputAction uiClickAction;

        public static Main GetInstance()
        {
            if (instance != null)
            {
                return instance;
            }

            instance = FindObjectOfType<Main>();
            if (instance == null)
            {
                Debug.LogError("Main.GetInstance: scene has no Main instance.");
            }

            return instance;
        }

        public UserDrawHandler GetUserDrawHandler()
        {
            if (userDrawHandler == null)
            {
                meshGenHandler ??= new MeshGenHandler(transform, domainMeshVisualSettings);
                userDrawHandler = new UserDrawHandler(imageSpriteResourcePath, imageSize, uiClickAction, meshGenHandler);
            }

            return userDrawHandler;
        }

        public MeshGenHandler GetMeshGenHandler()
        {
            meshGenHandler ??= new MeshGenHandler(transform, domainMeshVisualSettings);
            return meshGenHandler;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogError("Main only allows one instance, duplicate will be destroyed.");
                Destroy(gameObject);
                return;
            }

            instance = this;
            uiClickAction = ResolveUIClickAction();
            meshGenHandler = new MeshGenHandler(transform, domainMeshVisualSettings);
            userDrawHandler = new UserDrawHandler(imageSpriteResourcePath, imageSize, uiClickAction, meshGenHandler);
        }

        private void Update()
        {
            userDrawHandler?.Tick();
        }

        private InputAction ResolveUIClickAction()
        {
            PlayerInput playerInput = FindObjectOfType<PlayerInput>();
            InputAction action = null;

            if (playerInput != null && playerInput.actions != null)
            {
                action = playerInput.actions.FindAction("UI/Click", false);
            }

            if (action == null && InputSystem.actions != null)
            {
                action = InputSystem.actions.FindAction("UI/Click", false);
            }

            if (action == null)
            {
                Debug.LogError("Main: cannot find Input System action 'UI/Click'.");
                return null;
            }

            if (!action.enabled)
            {
                action.Enable();
            }

            return action;
        }
    }
}
