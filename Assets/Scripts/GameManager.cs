using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    
    [Header("Game State")]
    public bool gameStarted = false;
    public bool gameWon = false;
    
    [Header("References")]
    public Inventory playerInventory;
    public UIController uiController;
    public GameObject player;
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void Start()
    {
        if (player == null) player = GameObject.FindGameObjectWithTag("Player");
        if (playerInventory == null && player != null) playerInventory = player.GetComponent<Inventory>();
        if (uiController == null) uiController = FindObjectOfType<UIController>();
        
        gameStarted = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    
    public void OnKeyCollected()
    {
        if (uiController != null)
        {
            int keys = playerInventory != null ? playerInventory.KeysCollected : 0;
            uiController.ShowCenterMessage($"Key collected! ({keys}/3)", 2f);
        }
    }
    
    public void OnGameWon()
    {
        gameWon = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (uiController != null)
        {
            uiController.ShowCenterMessage("YOU ESCAPED! Press R to restart", 999f);
        }
    }
    
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = !Cursor.visible;
        }
        
        if (gameWon && Input.GetKeyDown(KeyCode.R))
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
