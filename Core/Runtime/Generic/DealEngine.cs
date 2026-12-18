using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Event;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// This DealEngine singleton is responsible for initializing the game table elements and managing the DEAL FSM.
    /// </summary>
    public class DealEngine : MonoBehaviour, IEventListener
    {
        static DealEngine _instance = null;
        private static bool _applicationIsQuitting = false;

        public static DealEngine Instance
        {
            get
            {
                // 只有「真的沒在跑」才短路。原本連 _applicationIsQuitting 也短路,
                // 而 WebGL 切分頁就會設起那個旗標(頁面沒關、遊戲還在跑),
                // 於是這個 getter 從此只回傳過期的 _instance(通常是 null)——
                // 教學看門狗因此取不到 FSM,回報裡的 lastAction 永遠是空的。
                if (!Application.isPlaying)
                {
                    return _instance;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<DealEngine>();
                    
                    // If no DealEngine found, log warning but don't create new one
                    if (_instance == null)
                    {
                        var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                        DealLogger.LogWarning(LogCategory.GameLogic, $"DealEngine.Instance: No DealEngine found in scene '{currentScene}'. Make sure a DealEngine exists in the scene.");
                    }
                }

                return _instance;
            }
        }

        public GlobalInfoSO globalInfoSO;

        /// <summary>
        /// Your DEAL card game global information config.
        /// </summary>
        public GlobalInfoSO GlobalInfoSO
        {
            get => globalInfoSO;
        }

        [SerializeField]
        protected internal DealFSM stateMachineComponent;

        /// <summary>
        /// DEAL FSM Unity component.
        /// </summary>
        /// <seealso cref="Mustaverse.DEAL.FSM" />
        public DealFSM StateMachineComponent
        {
            get => stateMachineComponent;
        }

        internal BaseTile[] activeSystemTileArray;

        /// <summary>
        /// The public system tiles to be used in the game.
        /// </summary>
        public BaseTile[] ActiveSystemTileArray
        {
            get => activeSystemTileArray;
        }

        internal BaseDeck[] activeSystemDeckArray;

        /// <summary>
        /// The public system such as the counting deck.
        /// </summary>
        public BaseDeck[] ActiveSystemDeckArray
        {
            get => activeSystemDeckArray;
        }

        // -------- CombatantEntity array (multi-enemy + future PVP combatants) --------

        internal readonly List<Mustaverse.DEAL.Combatant.CombatantEntity> enemyEntityList = new List<Mustaverse.DEAL.Combatant.CombatantEntity>();

        /// <summary>
        /// Authoritative <see cref="Mustaverse.DEAL.Combatant.CombatantEntity"/> instances
        /// representing the current encounter's enemies. Index 0 is the primary
        /// (legacy "boss") slot; subsequent indices are secondary enemies for
        /// multi-enemy encounters. Replaces the boss-on-SystemDeck[0] pattern.
        /// Populated by the game layer at encounter spawn time.
        /// </summary>
        public IReadOnlyList<Mustaverse.DEAL.Combatant.CombatantEntity> EnemyEntityArray => enemyEntityList;

        public void RegisterEnemyEntity(Mustaverse.DEAL.Combatant.CombatantEntity entity)
        {
            if (entity == null) return;
            if (enemyEntityList.Contains(entity)) return;
            enemyEntityList.Add(entity);
        }

        public void ClearEnemyEntities()
        {
            enemyEntityList.Clear();
        }

        protected internal BaseDeck[][] playerDeckArray;

        /// <summary>
        /// Current player's card holder deck.
        /// </summary>
        public BaseDeck[][] PlayerDeckArray
        {
            get => playerDeckArray;
        }

        protected internal List<Avatar> avatarList = new();

        /// <summary>
        /// All player avatars in the game.
        /// </summary>
        /// <typeparam name="Avatar"></typeparam>
        /// <returns></returns>
        public List<Avatar> AvatarList
        {
            get => avatarList;
        }

        internal Avatar localAvatar;

        /// <summary>
        /// current player avatar.
        /// </summary>
        public Avatar LocalAvatar
        {
            get => localAvatar;
        }

        public Avatar HostAvatar
        {
            get
            {
                foreach (var avatar in avatarList)
                {
                    if (NetworkEventSystem.IsOwnedByMasterClient(avatar.gameObject))
                    {
                        return avatar;
                    }
                }
                return avatarList[0];
            }
        }

        public int LocalAvatarId
        {
            get
            {
                if (LocalAvatar != null)
                {
                    return LocalAvatar.PlayerId;
                }
                else
                {
                    return -1;
                }
            }
        }
        
        public int LocalAvatarSeatIndex
        {
            get
            {
                if (LocalAvatar != null)
                {
                    for (var i = 0; i < avatarList.Count; i++)
                    {
                        if (avatarList[i].PlayerId == LocalAvatar.PlayerId)
                        {
                            return i;
                        }
                    }
                }
                return -1;
            }
        }

        public int[] AllPlayerIds { get; set; }

        [SerializeField]
        internal BaseTable table;

        /// <summary>
        /// Game table prefab with settings.
        /// </summary>
        public BaseTable Table
        {
            get => table;
        }

        [SerializeField]
        private bool isAutoStart = false;

        private void Awake()
        {
            // 見 ViewManager.Awake 的說明:WebGL 上 OnApplicationQuit 在切分頁時就會
            // 送出,頁面卻沒關、遊戲繼續跑。這個旗標原本只設不清,之後每次載入場景
            // 都會被這裡的 early-return 擋掉 —— 引擎不啟動、FSM 不啟動,
            // 表現就是「教學卡在 TutorialStart,而且不是每次都中」。
            // 新的 DealEngine 正在 Awake 就證明應用還活著。
            _applicationIsQuitting = false;

            if (!Application.isPlaying)
            {
                return;
            }

            // If no instance exists, make this the instance
            if (_instance == null)
            {
                _instance = this;
            }
            // If an instance already exists and it's not this one, destroy this duplicate
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            // Don't initialize if application is quitting
            if (_applicationIsQuitting || !Application.isPlaying)
            {
                return;
            }

            NetworkEventSystem.AttachListener(EventType.STATE_EVENT, this);
            InitPlayer();
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this)
            {
                NetworkEventSystem.DetachListener(EventType.STATE_EVENT, this);
                _instance = null;
            }
            else
            {
                // 非 singleton 的那一份也可能註冊過(場景切換競態),不解除會留下
                // 指向已銷毀物件的 listener。
                NetworkEventSystem.DetachListener(EventType.STATE_EVENT, this);
            }
        }

        private void OnApplicationQuit()
        {
            _applicationIsQuitting = true;
        }

        /// <summary>
        /// Init the game global information cofing to load the game table.
        /// </summary>
        public void InitTable()
        {
            playerDeckArray = new BaseDeck[globalInfoSO.MaxPlayerCount][];
            activeSystemTileArray = new BaseTile[table.SystemTileArray.Length];
            for (var i = 0; i < table.SystemTileArray.Length; i++)
            {
                activeSystemTileArray[i] = table.SystemTileArray[i];
                activeSystemTileArray[i].Index = i;
                activeSystemTileArray[i].Actor = ActionActor.SystemTile;
                if (globalInfoSO.Tiles != null && i < globalInfoSO.Tiles.Length)
                {
                    activeSystemTileArray[i].GetComponent<BaseTile>().InitCardData(globalInfoSO.Tiles[i]);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.GameLogic,
                        $"InitTable: missing GlobalInfoSO.Tiles[{i}] (table tiles={table.SystemTileArray.Length}, config tiles={globalInfoSO.Tiles?.Length ?? 0}).");
                }
            }

            activeSystemDeckArray = new BaseDeck[table.SystemDeckArray.Length];
            for (var i = 0; i < table.SystemDeckArray.Length; i++)
            {
                activeSystemDeckArray[i] = table.SystemDeckArray[i];
                activeSystemDeckArray[i].Index = i;
                activeSystemDeckArray[i].Actor = ActionActor.SystemDeck;
                if (globalInfoSO.SystemDecks != null && i < globalInfoSO.SystemDecks.Length)
                {
                    activeSystemDeckArray[i].GetComponent<BaseDeck>().InitDeck(globalInfoSO.SystemDecks[i]);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.GameLogic,
                        $"InitTable: missing GlobalInfoSO.SystemDecks[{i}] (table decks={table.SystemDeckArray.Length}, config decks={globalInfoSO.SystemDecks?.Length ?? 0}).");
                }
            }

            for (var i = 0; i < globalInfoSO.MaxPlayerCount; i++)
            {
                playerDeckArray[i] = new BaseDeck[globalInfoSO.DeckPerPlayer];
                for (var j = 0; j < globalInfoSO.DeckPerPlayer; j++)
                {
                    playerDeckArray[i][j] = table.UserDeckArray[i].Decks[j];
                    // playerDeckArray[i][j].InitDeck(globalInfoSO.PlayerDecks[j]);
                    // TODO: think about whether player deck needs to be initialized
                    playerDeckArray[i][j].Index = j;
                    playerDeckArray[i][j].Actor = ActionActor.SpecificPlayer;
                }
            }
        }

        public void InitTableReverse()
        {
            playerDeckArray = new BaseDeck[globalInfoSO.MaxPlayerCount][];
            activeSystemTileArray = new BaseTile[table.SystemTileArray.Length];
            for (var i = 0; i < table.SystemTileArray.Length; i++)
            {
                var j = table.SystemTileArray.Length - i - 1;
                if (globalInfoSO.Tiles != null && j >= 0 && j < globalInfoSO.Tiles.Length)
                {
                    table.SystemTileArray[i].GetComponent<BaseTile>().InitCardData(globalInfoSO.Tiles[j]);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.GameLogic,
                        $"InitTableReverse: missing GlobalInfoSO.Tiles[{j}] (table tiles={table.SystemTileArray.Length}, config tiles={globalInfoSO.Tiles?.Length ?? 0}).");
                }
                activeSystemTileArray[i] = table.SystemTileArray[j];
                activeSystemTileArray[i].Index = i;
                activeSystemTileArray[i].Actor = ActionActor.SystemTile;
            }
            activeSystemDeckArray = new BaseDeck[table.SystemDeckArray.Length];
            for (var i = 0; i < table.SystemDeckArray.Length; i++)
            {
                var j = table.SystemDeckArray.Length - i - 1;
                if (globalInfoSO.SystemDecks != null && j >= 0 && j < globalInfoSO.SystemDecks.Length)
                {
                    table.SystemDeckArray[i].GetComponent<BaseDeck>().InitDeck(globalInfoSO.SystemDecks[j]);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.GameLogic,
                        $"InitTableReverse: missing GlobalInfoSO.SystemDecks[{j}] (table decks={table.SystemDeckArray.Length}, config decks={globalInfoSO.SystemDecks?.Length ?? 0}).");
                }
                activeSystemDeckArray[i] = table.SystemDeckArray[j];
                activeSystemDeckArray[i].Index = i;
                activeSystemDeckArray[i].Actor = ActionActor.SystemDeck;
            }

            for (var i = 0; i < globalInfoSO.MaxPlayerCount; i++)
            {
                var reverseIndex = globalInfoSO.MaxPlayerCount - i - 1;
                playerDeckArray[i] = new BaseDeck[globalInfoSO.DeckPerPlayer];
                for (var j = 0; j < globalInfoSO.DeckPerPlayer; j++)
                {
                    playerDeckArray[i][j] = table.UserDeckArray[reverseIndex].Decks[j];
                    // playerDeckArray[i][j].InitDeck(globalInfoSO.PlayerDecks[j]);
                    // TODO: think about whether player deck needs to be initialized
                    playerDeckArray[i][j].Index = j;
                    playerDeckArray[i][j].Actor = ActionActor.SpecificPlayer;
                }
            }
        }

        /// <summary>
        /// Init the avatar for the game player.
        /// </summary>
        public virtual void InitPlayer()
        {
            var player = SpawnAvatar();
            player.transform.SetParent(Table.SeatArray[0].transform);
            player.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            player.transform.localScale = Vector3.one;
        }

        public virtual GameObject SpawnAvatar()
        {
            var player = NetworkEventSystem.Instantiate(globalInfoSO.AvatarPrefabPath, Vector3.zero, Quaternion.identity);

            var avatar = player.GetComponent<Avatar>();

            if (avatar.IsMine && localAvatar == null)
            {
                localAvatar = avatar;
                // find the main camera and set the avatar as its child
                var mainCamera = Camera.main;
                if (mainCamera != null)
                {
                    localAvatar.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
            }

            return player;
        }

        /// <summary>
        /// Add avatar to the game when player join the room.
        /// </summary>
        /// <param name="avatar"></param>
        public void AvatarJoin(Avatar avatar)
        {
            if (avatarList.Contains(avatar))
            {
                return;
            }
            //Invoke this if needed all extra players to be AI
            if (!globalInfoSO.EnableLocalMultiplayer && avatarList.Exists(a => NetworkEventSystem.IsSameViewOwner(a, avatar)))
            {
                avatar.AvatarType = avatar.IsMine ? GlobalEnum.AvatarType.Npc : GlobalEnum.AvatarType.OtherNpc;
                avatar.RandomName(); //TODO: Sync name
            }
            else
            {
                avatar.AvatarType = avatar.IsMine ? GlobalEnum.AvatarType.Player : GlobalEnum.AvatarType.OtherPlayer;
            }
            //End of invoke to be AI
            avatarList.Add(avatar);

            avatar.SeatId = avatarList.Count - 1;

            if (isAutoStart && avatarList.Count == globalInfoSO.MaxPlayerCount)
            {
                StartGame();
            }
        }

        public void ReadyCheck()
        {
            var p = new ActionPayload()
            {
                eventKey = "Connection",
                actionName = "NetworkReady",
                actionTargetId = LocalAvatarId,
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, p);
        }

        /// <summary>
        /// Start game with the global information config.
        /// </summary>
        /// <param name="infoKey"></param>
        public virtual void StartGame(string infoKey = "")
        {
            // Photon Specific
            if (NetworkEventSystem.IsMasterClient)
            {
                InitTable();
            }
            else
            {
                InitTableReverse();
            }
            RefreshSeat();
            
            // Hook for derived classes to inject logic before FSM starts
            OnBeforeStartFSM();
            
            stateMachineComponent.StartFSM();
        }

        /// <summary>
        /// Called after table initialization and seat refresh, but before the FSM starts.
        /// Override this in derived classes to apply game-specific configuration.
        /// </summary>
        protected virtual void OnBeforeStartFSM()
        {
            // Default implementation does nothing
        }

        /// <summary>
        /// Clean up the game settings and leave the room.
        /// </summary>
        public void ClearGame()
        {
            if (table != null)
                Destroy(table.gameObject);

            globalInfoSO = null;
            avatarList.Clear();
            stateMachineComponent.TerminateFSM();
        }

        /// <summary>
        /// Check if all players are ready.
        /// </summary>
        public bool IsGameReady()
        {
            for (int i = 0; i < globalInfoSO.MaxPlayerCount; i++)
            {
                if (!avatarList[i].is_Ready)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Reresh the seat of all players.
        /// </summary>
        protected virtual void RefreshSeat()
        {
            // reorder avatarList based on id
            avatarList.Sort((a, b) => a.ViewId.CompareTo(b.ViewId));
            for (int i = 0; i < globalInfoSO.MaxPlayerCount; i++)
            {
                if (avatarList[i] != null)
                {
                    avatarList[i].SetSeat(i);
                    for (var j = 0; j < globalInfoSO.DeckPerPlayer; j++)
                    {
                        playerDeckArray[i][j].avatar = avatarList[i];
                    }
                    avatarList[i].deck = playerDeckArray[i];
                }
            }

            stateMachineComponent.UpdateAlivePlayerCount();
        }

        /// <summary>
        /// Handle Different events fired by NetworkEventSystem.
        /// </summary>
        /// <param name="e"></param>
        public virtual void OnEvent(EventMsg e)
        {
            switch (e.Type)
            {
                case EventType.STATE_EVENT:
                    {
                        if (e.Data is StateEventPayload payload)
                        {
                            switch (payload.eventKey)
                            {
                                case "GameOver":
                                    {
                                        ClearGame();
                                        break;
                                    }
                                case "TakeSeat":
                                    {
                                        RefreshSeat();
                                        break;
                                    }
                            }
                        }
                        break;
                    }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}
