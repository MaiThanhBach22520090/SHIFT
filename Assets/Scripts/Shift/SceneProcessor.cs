using Fusion.Addons.KCC;
using UnityEngine;

public class SceneProcessor : KCCProcessor
{
    [SerializeField] private bool MoveToNextScene;

    public override async void OnEnter(KCC kcc, KCCData data)
    {
        WorldManager worldManager = WorldManager.Singleton;
        GameSceneManager gameSceneManager = GameSceneManager.Singleton;

        if (MoveToNextScene)
        {
            if (worldManager != null)
            {

                worldManager.currentGoal++;
                worldManager.RequestDisable(this.gameObject.name);

                if (worldManager.currentGoal == worldManager.goalList.Count)
                {
                    gameSceneManager.LoadNextScene();
                    await gameSceneManager.LoadScreen();
                }
            }
        }
        else
        {
            gameSceneManager.ReloadScene();
        }
    }

}
