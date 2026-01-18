using Fusion;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum GameState
{
    Waiting,
    Playing,
}

public class PlayerManager : NetworkBehaviour, IPlayerJoined, IPlayerLeft
{
    private static PlayerManager _singleton;
    public static PlayerManager Singleton => _singleton;

    [SerializeField] private NetworkPrefabRef playerPrefab;

    [Networked] public Player Winner { get; set; }
    [Networked, Capacity(12)] public NetworkDictionary<PlayerRef, Player> Players => default;
    [Networked, OnChangedRender(nameof(GameStateChanged))] public GameState State { get; set; }

    public override void Spawned()
    {
        if (_singleton == null)
        {
            _singleton = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Runner.Despawn(Object);
            Debug.LogWarning("Multiple PlayerManagers found - keeping the original");
        }

        if (Object != null && Object.IsValid)
        {
            Winner = null;
            State = GameState.Waiting;
            UIManager.Singleton.SetWaitUI(State, Winner);
            Runner.SetIsSimulated(Object, true);
        }
    }

    private void OnDestroy()
    {
        if (_singleton == this)
        {
            _singleton = null;
        }
    }

    public bool CheckPlayerStuck()
    {
        foreach (KeyValuePair<PlayerRef, Player> player in Players)
        {
            if (player.Value.CheckStuck()) return true;
        }

        return false;
    }

    public void FreezeAllPlayer()
    {
        foreach (KeyValuePair<PlayerRef, Player> player in Players)
        {
            player.Value.FreezeMovement();
        }
    }

    public void UnFreezeAllPlayer()
    {
        foreach (KeyValuePair<PlayerRef, Player> player in Players)
        {
            player.Value.UnFreezeMovement();
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (Players.Count < 1)
            return;

        if (Runner.IsServer && State == GameState.Waiting)
        {
            bool areAllReady = true;
            foreach (KeyValuePair<PlayerRef, Player> player in Players)
            {
                if (!player.Value.IsReady)
                {
                    areAllReady = false;
                    break;
                }
            }


            if (areAllReady)
            {
                if (Winner != null) GameSceneManager.Singleton.LoadNextScene();

                State = GameState.Playing;
                Winner = null;
                PreparePlayers();
            }
        }

        if (State == GameState.Playing && !Runner.IsResimulation)
            UIManager.Singleton.UpdateLeaderboard(Players.OrderByDescending(p => p.Value.Score).ToArray());
    }

    private void GameStateChanged()
    {
        UIManager.Singleton.SetWaitUI(State, Winner);
    }

    private void PreparePlayers()
    {
        WorldManager.Singleton.gameObject.GetComponent<GameLogic>().PreparePlayers();
    }

    public void UnreadyAll()
    {
        foreach (KeyValuePair<PlayerRef, Player> player in Players)
            player.Value.IsReady = false;
    }


    void IPlayerJoined.PlayerJoined(PlayerRef player)
    {
        if (HasStateAuthority)
        {
            WorldManager.Singleton.gameObject.GetComponent<GameLogic>().GetNextSpawnpoint(90f, out Vector3 position, out Quaternion rotation);
            NetworkObject playerObject = Runner.Spawn(playerPrefab, position, rotation, player);
            Players.Add(player, playerObject.GetComponent<Player>());
        }
    }

    void IPlayerLeft.PlayerLeft(PlayerRef player)
    {
        if (!HasStateAuthority)
            return;

        if (Players.TryGet(player, out Player playerBehaviour))
        {
            Players.Remove(player);
            Runner.Despawn(playerBehaviour.Object);
        }
    }

    public void LevelFinish(Collider other)
    {
        if (Runner.IsServer &&
            Winner == null &&
            other.attachedRigidbody != null &&
            other.attachedRigidbody.TryGetComponent(out Player player))
        {
            UnreadyAll();
            Winner = player;
            State = GameState.Waiting;
        }
    }

    public void ReloadLevel(Collider other)
    {
        if (Runner.IsServer)
        {
            GameSceneManager.Singleton.ReloadScene();
            PreparePlayers();
        }
    }
}