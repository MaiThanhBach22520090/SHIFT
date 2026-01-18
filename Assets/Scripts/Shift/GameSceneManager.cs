using Fusion;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSceneManager : NetworkBehaviour
{
    private static GameSceneManager _singleton;
    public static GameSceneManager Singleton => _singleton;
    public bool IsLoading;

    TickTimer SwitchCooldown;

    public override void Spawned()
    {
        if (_singleton == null)
        {
            _singleton = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            if (Object != null)
            {
                Runner.Despawn(Object);
                Debug.LogWarning("Multiple GameSceneManager found - keeping the original");
            }
        }
    }

    public void LoadNextScene()
    {
        if (!Runner.IsSceneAuthority) return;

        int sceneIndex = WorldManager.Singleton.currentSceneIndex;

        if (sceneIndex < SceneManager.sceneCountInBuildSettings - 1)
        {
            Runner.UnloadScene(SceneRef.FromIndex(sceneIndex));
            Runner.LoadScene(SceneRef.FromIndex(sceneIndex + 1), LoadSceneMode.Additive);
            WorldManager.Singleton.GetComponent<GameLogic>().PreparePlayers();
        }
    }

    public void ReloadScene()
    {
        if (!Runner.IsSceneAuthority) return;

        int sceneIndex = WorldManager.Singleton.currentSceneIndex;
        Runner.UnloadScene(SceneRef.FromIndex(sceneIndex));
        Runner.LoadScene(SceneRef.FromIndex(sceneIndex), LoadSceneMode.Additive);
        WorldManager.Singleton.GetComponent<GameLogic>().PreparePlayers();
    }

    public async Task LoadScreen()
    {
        UIManager.Singleton.loadingScreen.SetActive(true);
        IsLoading = true;

        await Task.Delay(1000);
        UIManager.Singleton.loadingScreen.SetActive(false);
        IsLoading = false;
    }
}