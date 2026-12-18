#if UNITY_EDITOR
using UnityEditor;
using Mustaverse.DEAL.Poker;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Core.Editor
{
    /// <summary>
    /// DEAL Table Info Editor - 顯示 GlobalInfoSO 中的 Tile 和 Deck 資訊，以及 State Machine 管理
    /// </summary>
    public class DealGameInfoEditorWindow : EditorWindow
    {
        private GlobalInfoSO targetGlobalInfoSO;
        private ScriptableStateMachine targetStateMachine;
        private SerializedObject serializedStateMachine;
        private SerializedProperty transitionsProperty;
        
        // 主標籤頁選擇
        private int selectedMainTab = 0;
        private readonly string[] mainTabNames = { "Game Info", "State Machine" };
        
        // Tile 和 Deck 的折疊狀態
        private Dictionary<int, bool> tileCardPoolExpanded = new Dictionary<int, bool>();
        private Dictionary<int, bool> deckCardPoolExpanded = new Dictionary<int, bool>();
        
        // State Machine 的折疊狀態
        private Dictionary<int, bool> transitionExpanded = new Dictionary<int, bool>();
        
        // State 節點視圖模式
        private bool showNodeView = true;
        private FSMGraphView graphView;
        
        // Tile 和 Deck 的卡牌列表滾動位置
        private Dictionary<int, Vector2> tileCardPoolScrollPos = new Dictionary<int, Vector2>();
        private Dictionary<int, Vector2> deckCardPoolScrollPos = new Dictionary<int, Vector2>();
        
        // State Machine 的滾動位置
        private Vector2 stateMachineScrollPos = Vector2.zero;
        
        // Tile 和 Deck 的 Tab 選擇
        private int selectedTileTab = 0;
        private int selectedSystemDeckTab = 0;
        private int selectedPlayerDeckTab = 0;
        
        // UI 樣式
        private GUIStyle sectionStyle;
        private bool stylesInitialized = false;

        [MenuItem("Tools/DEAL/Game Info")]
        public static void ShowWindow()
        {
            var window = GetWindow<DealGameInfoEditorWindow>("DEAL Game Info");
            window.minSize = new Vector2(700, 600);
            window.Show();
        }

        private void CreateGUI()
        {
            // 初始化 UIElements 容器
            // GraphView 會在需要時添加到這裡
        }
        
        private void OnEnable()
        {
            InitializeStyles();
        }
        
        private void OnDisable()
        {
            if (graphView != null && rootVisualElement != null)
            {
                rootVisualElement.Remove(graphView);
                graphView = null;
            }
        }

        private void InitializeStyles()
        {
            if (stylesInitialized) return;
            
            sectionStyle = new GUIStyle(EditorStyles.helpBox) 
            { 
                padding = new RectOffset(10, 10, 10, 10) 
            };
            
            stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!stylesInitialized)
            {
                InitializeStyles();
            }

            EditorGUILayout.BeginVertical();
            
            EditorGUILayout.Space(8);

            // The Design Board reads the same game in plain sentences and can check it for mistakes.
            if (GUILayout.Button("Open the Design Board  —  開啟設計板", GUILayout.Height(24)))
            {
                Mustaverse.DEAL.EditorTools.DealDesignBoardWindow.Open();
            }
            EditorGUILayout.Space(4);

            // 主標籤頁導航
            selectedMainTab = GUILayout.Toolbar(selectedMainTab, mainTabNames);
            EditorGUILayout.Space(5);
            
            // 根據選中的標籤頁顯示內容
            switch (selectedMainTab)
            {
                case 0: // Game Info
                    DrawGameInfoTab();
                    break;
                case 1: // State Machine
                    DrawStateMachineTab();
                    break;
            }
            
            EditorGUILayout.EndVertical();
        }

        private void DrawGameInfoTab()
        {
            // GlobalInfoSO 選擇
            DrawGlobalInfoSOSelection();
            
            EditorGUILayout.Space(8);
            
            if (targetGlobalInfoSO == null)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.HelpBox("請先選擇 GlobalInfoSO 以查看關卡資訊", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }
            
            // 顯示 Tile 資訊
            DrawTilesInfo();
            
            EditorGUILayout.Space(8);
            
            // 顯示 Deck 資訊
            DrawDecksInfo();
        }

        private void DrawStateMachineTab()
        {
            EditorGUILayout.BeginVertical(sectionStyle);
            EditorGUILayout.LabelField("🎮 選擇 State Machine", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("State Machine:", GUILayout.Width(120));
            targetStateMachine = (ScriptableStateMachine)EditorGUILayout.ObjectField(targetStateMachine, typeof(ScriptableStateMachine), false);
            if (GUILayout.Button("從 GlobalInfoSO 載入", GUILayout.Width(150)))
            {
                LoadStateMachineFromGlobalInfo();
            }
            if (GUILayout.Button("自動查找", GUILayout.Width(80)))
            {
                FindStateMachine();
            }
            EditorGUILayout.EndHorizontal();
            
            if (targetStateMachine != null)
            {
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField($"名稱: {targetStateMachine.name}", EditorStyles.miniLabel);
                
                // 更新 SerializedObject
                if (serializedStateMachine == null || serializedStateMachine.targetObject != targetStateMachine)
                {
                    serializedStateMachine = new SerializedObject(targetStateMachine);
                    transitionsProperty = serializedStateMachine.FindProperty("transitions");
                }
                
                serializedStateMachine.Update();
                
                // 顯示 InitialState
                var initialState = targetStateMachine.InitialState;
                if (initialState != null)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField("初始狀態:", EditorStyles.miniLabel, GUILayout.Width(80));
                    EditorGUI.BeginDisabledGroup(true);
                    EditorGUILayout.ObjectField(initialState, typeof(ScriptableState), false);
                    EditorGUI.EndDisabledGroup();
                    if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                    {
                        Selection.activeObject = initialState;
                        EditorUtility.FocusProjectWindow();
                        EditorGUIUtility.PingObject(initialState);
                    }
                    EditorGUILayout.EndHorizontal();
                }
                else
                {
                    EditorGUILayout.LabelField("初始狀態: 無", EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(8);
            
            if (targetStateMachine == null)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.HelpBox("請先選擇 State Machine 以查看詳細資訊", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }
            
            // 顯示 Transitions
            DrawTransitionsInfo();
        }

        private void DrawGlobalInfoSOSelection()
        {
            EditorGUILayout.BeginVertical(sectionStyle);
            EditorGUILayout.LabelField("🎯 選擇 GlobalInfoSO", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("GlobalInfoSO:", GUILayout.Width(100));
            targetGlobalInfoSO = (GlobalInfoSO)EditorGUILayout.ObjectField(targetGlobalInfoSO, typeof(GlobalInfoSO), false);
            if (GUILayout.Button("自動查找", GUILayout.Width(80)))
            {
                FindGlobalInfoSO();
            }
            EditorGUILayout.EndHorizontal();
            
            if (targetGlobalInfoSO != null)
            {
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField($"遊戲名稱: {targetGlobalInfoSO.GameName}", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"最大玩家數: {targetGlobalInfoSO.MaxPlayerCount}", EditorStyles.miniLabel);
            }
            
            EditorGUILayout.EndVertical();
        }

        private void DrawTilesInfo()
        {
            if (targetGlobalInfoSO.Tiles == null || targetGlobalInfoSO.Tiles.Length == 0)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.HelpBox("GlobalInfoSO.Tiles 為空", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.BeginVertical(sectionStyle);
            EditorGUILayout.LabelField($"📋 Tiles ({targetGlobalInfoSO.Tiles.Length} 個 TileSO)", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            
            // 創建 Tab 標籤
            string[] tileTabNames = new string[targetGlobalInfoSO.Tiles.Length];
            for (int i = 0; i < targetGlobalInfoSO.Tiles.Length; i++)
            {
                var tileSO = targetGlobalInfoSO.Tiles[i];
                if (tileSO != null)
                {
                    tileTabNames[i] = $"Tile [{i}]";
                }
                else
                {
                    tileTabNames[i] = $"Tile [{i}] (null)";
                }
            }
            
            // 確保選中的 tab 索引有效
            if (selectedTileTab >= targetGlobalInfoSO.Tiles.Length)
            {
                selectedTileTab = 0;
            }
            
            // 顯示 Tab 工具欄
            selectedTileTab = GUILayout.Toolbar(selectedTileTab, tileTabNames);
            EditorGUILayout.Space(5);
            
            // 顯示選中 Tile 的詳細資訊
            if (selectedTileTab >= 0 && selectedTileTab < targetGlobalInfoSO.Tiles.Length)
            {
                var tileSO = targetGlobalInfoSO.Tiles[selectedTileTab];
                if (tileSO != null)
                {
                    DrawTileDetails(selectedTileTab, tileSO);
                }
                else
                {
                    EditorGUILayout.HelpBox("選中的 TileSO 為 null", MessageType.Warning);
                }
            }
            
            EditorGUILayout.EndVertical();
        }

        private void DrawTileDetails(int tileIndex, TileSO tileSO)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // TileSO 標題和引用
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Tile [{tileIndex}]", EditorStyles.boldLabel, GUILayout.Width(80));
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.ObjectField(tileSO, typeof(TileSO), false);
            EditorGUI.EndDisabledGroup();
            if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(22)))
            {
                Selection.activeObject = tileSO;
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(tileSO);
            }
            EditorGUILayout.EndHorizontal();
            
            // TileSO 資訊
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"名稱: {tileSO.name}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Tile Index: {tileSO.Index}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            if (tileSO.CardPool != null && tileSO.CardPool.Count > 0)
            {
                EditorGUILayout.Space(5);
                
                // 卡牌池折疊控制
                if (!tileCardPoolExpanded.ContainsKey(tileIndex))
                {
                    tileCardPoolExpanded[tileIndex] = true; // 預設展開
                }
                
                EditorGUILayout.BeginHorizontal();
                tileCardPoolExpanded[tileIndex] = EditorGUILayout.Foldout(tileCardPoolExpanded[tileIndex], 
                    $"卡牌池 ({tileSO.CardPool.Count} 張)", true);
                EditorGUILayout.EndHorizontal();
                
                // 顯示 CardSO 列表（折疊控制）
                if (tileCardPoolExpanded[tileIndex])
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.Space(3);
                    
                    // 獲取或初始化滾動位置
                    if (!tileCardPoolScrollPos.ContainsKey(tileIndex))
                    {
                        tileCardPoolScrollPos[tileIndex] = Vector2.zero;
                    }
                    
                    // 計算 ScrollView 高度（每張卡牌約 22px，最多 400px）
                    float scrollViewHeight = Mathf.Min(tileSO.CardPool.Count * 22 + 10, 400);
                    tileCardPoolScrollPos[tileIndex] = EditorGUILayout.BeginScrollView(tileCardPoolScrollPos[tileIndex], GUILayout.Height(scrollViewHeight));
                    
                    for (int j = 0; j < tileSO.CardPool.Count; j++)
                    {
                        var cardSO = tileSO.CardPool[j];
                        if (cardSO != null)
                        {
                            EditorGUILayout.BeginHorizontal();
                            
                            // 序號
                            EditorGUILayout.LabelField($"#{j + 1}", GUILayout.Width(35));
                            
                            // CardSO 引用
                            EditorGUI.BeginDisabledGroup(true);
                            EditorGUILayout.ObjectField(cardSO, typeof(CardSO), false, GUILayout.Height(20));
                            EditorGUI.EndDisabledGroup();
                            
                            // 卡牌資訊（Suit 和 Number）
                            try
                            {
                                var suit = cardSO.Suit();
                                var number = cardSO.Number();
                                if (suit != GlobalEnum.PokerSuit.None && number > 0)
                                {
                                    EditorGUILayout.LabelField($"{suit} {number}", EditorStyles.miniLabel, GUILayout.Width(100));
                                }
                            }
                            catch { }
                            
                            GUILayout.FlexibleSpace();
                            
                            // 搜索按鈕
                            if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                            {
                                Selection.activeObject = cardSO;
                                EditorUtility.FocusProjectWindow();
                                EditorGUIUtility.PingObject(cardSO);
                            }
                            
                            EditorGUILayout.EndHorizontal();
                        }
                    }
                    
                    EditorGUILayout.EndScrollView();
                    EditorGUI.indentLevel--;
                }
            }
            else
            {
                EditorGUILayout.LabelField("CardPool 為空", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawDecksInfo()
        {
            // SystemDecks
            if (targetGlobalInfoSO.SystemDecks != null && targetGlobalInfoSO.SystemDecks.Length > 0)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.LabelField($"🃏 SystemDecks ({targetGlobalInfoSO.SystemDecks.Length} 個 DeckSO)", EditorStyles.boldLabel);
                EditorGUILayout.Space(5);
                
                // 創建 Tab 標籤
                string[] deckTabNames = new string[targetGlobalInfoSO.SystemDecks.Length];
                for (int i = 0; i < targetGlobalInfoSO.SystemDecks.Length; i++)
                {
                    var deckSO = targetGlobalInfoSO.SystemDecks[i];
                    if (deckSO != null)
                    {
                        deckTabNames[i] = $"Deck [{i}]";
                    }
                    else
                    {
                        deckTabNames[i] = $"Deck [{i}] (null)";
                    }
                }
                
                // 確保選中的 tab 索引有效
                if (selectedSystemDeckTab >= targetGlobalInfoSO.SystemDecks.Length)
                {
                    selectedSystemDeckTab = 0;
                }
                
                // 顯示 Tab 工具欄
                selectedSystemDeckTab = GUILayout.Toolbar(selectedSystemDeckTab, deckTabNames);
                EditorGUILayout.Space(5);
                
                // 顯示選中 Deck 的詳細資訊
                if (selectedSystemDeckTab >= 0 && selectedSystemDeckTab < targetGlobalInfoSO.SystemDecks.Length)
                {
                    var deckSO = targetGlobalInfoSO.SystemDecks[selectedSystemDeckTab];
                    if (deckSO != null)
                    {
                        DrawDeckDetails(selectedSystemDeckTab, deckSO, false);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox("選中的 DeckSO 為 null", MessageType.Warning);
                    }
                }
                
                EditorGUILayout.EndVertical();
                
                EditorGUILayout.Space(8);
            }

            // PlayerDecks
            if (targetGlobalInfoSO.PlayerDecks != null && targetGlobalInfoSO.PlayerDecks.Length > 0)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.LabelField($"👤 PlayerDecks ({targetGlobalInfoSO.PlayerDecks.Length} 個 DeckSO)", EditorStyles.boldLabel);
                EditorGUILayout.Space(5);
                
                // 創建 Tab 標籤
                string[] playerDeckTabNames = new string[targetGlobalInfoSO.PlayerDecks.Length];
                for (int i = 0; i < targetGlobalInfoSO.PlayerDecks.Length; i++)
                {
                    var deckSO = targetGlobalInfoSO.PlayerDecks[i];
                    if (deckSO != null)
                    {
                        playerDeckTabNames[i] = $"Deck [{i}]";
                    }
                    else
                    {
                        playerDeckTabNames[i] = $"Deck [{i}] (null)";
                    }
                }
                
                // 確保選中的 tab 索引有效
                if (selectedPlayerDeckTab >= targetGlobalInfoSO.PlayerDecks.Length)
                {
                    selectedPlayerDeckTab = 0;
                }
                
                // 顯示 Tab 工具欄
                selectedPlayerDeckTab = GUILayout.Toolbar(selectedPlayerDeckTab, playerDeckTabNames);
                EditorGUILayout.Space(5);
                
                // 顯示選中 Deck 的詳細資訊
                if (selectedPlayerDeckTab >= 0 && selectedPlayerDeckTab < targetGlobalInfoSO.PlayerDecks.Length)
                {
                    var deckSO = targetGlobalInfoSO.PlayerDecks[selectedPlayerDeckTab];
                    if (deckSO != null)
                    {
                        DrawDeckDetails(selectedPlayerDeckTab, deckSO, true);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox("選中的 DeckSO 為 null", MessageType.Warning);
                    }
                }
                
                EditorGUILayout.EndVertical();
            }
            else if (targetGlobalInfoSO.SystemDecks == null || targetGlobalInfoSO.SystemDecks.Length == 0)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.HelpBox("GlobalInfoSO.SystemDecks 和 PlayerDecks 為空", MessageType.Info);
                EditorGUILayout.EndVertical();
            }
        }

        private void DrawDeckDetails(int deckIndex, DeckSO deckSO, bool isPlayerDeck)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // DeckSO 標題和引用
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Deck [{deckIndex}]", EditorStyles.boldLabel, GUILayout.Width(80));
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.ObjectField(deckSO, typeof(DeckSO), false);
            EditorGUI.EndDisabledGroup();
            if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(22)))
            {
                Selection.activeObject = deckSO;
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(deckSO);
            }
            EditorGUILayout.EndHorizontal();
            
            // DeckSO 資訊
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"名稱: {deckSO.name}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Deck Index: {deckSO.index}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            if (deckSO.CardPool != null && deckSO.CardPool.Count > 0)
            {
                EditorGUILayout.Space(5);
                
                // 卡牌池折疊控制
                int deckKey = isPlayerDeck ? (1000 + deckIndex) : deckIndex;
                if (!deckCardPoolExpanded.ContainsKey(deckKey))
                {
                    deckCardPoolExpanded[deckKey] = true; // 預設展開
                }
                
                EditorGUILayout.BeginHorizontal();
                deckCardPoolExpanded[deckKey] = EditorGUILayout.Foldout(deckCardPoolExpanded[deckKey], 
                    $"卡牌池 ({deckSO.CardPool.Count} 張)", true);
                EditorGUILayout.EndHorizontal();
                
                // 顯示 CardSO 列表（折疊控制）
                if (deckCardPoolExpanded[deckKey])
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.Space(3);
                    
                    // 獲取或初始化滾動位置
                    if (!deckCardPoolScrollPos.ContainsKey(deckKey))
                    {
                        deckCardPoolScrollPos[deckKey] = Vector2.zero;
                    }
                    
                    // 計算 ScrollView 高度（每張卡牌約 22px，最多 400px）
                    float scrollViewHeight = Mathf.Min(deckSO.CardPool.Count * 22 + 10, 400);
                    deckCardPoolScrollPos[deckKey] = EditorGUILayout.BeginScrollView(deckCardPoolScrollPos[deckKey], GUILayout.Height(scrollViewHeight));
                    
                    for (int j = 0; j < deckSO.CardPool.Count; j++)
                    {
                        var cardSO = deckSO.CardPool[j];
                        if (cardSO != null)
                        {
                            EditorGUILayout.BeginHorizontal();
                            
                            // 序號
                            EditorGUILayout.LabelField($"#{j + 1}", GUILayout.Width(35));
                            
                            // CardSO 引用
                            EditorGUI.BeginDisabledGroup(true);
                            EditorGUILayout.ObjectField(cardSO, typeof(CardSO), false, GUILayout.Height(20));
                            EditorGUI.EndDisabledGroup();
                            
                            // 卡牌資訊（Suit 和 Number）
                            try
                            {
                                var suit = cardSO.Suit();
                                var number = cardSO.Number();
                                if (suit != GlobalEnum.PokerSuit.None && number > 0)
                                {
                                    EditorGUILayout.LabelField($"{suit} {number}", EditorStyles.miniLabel, GUILayout.Width(100));
                                }
                            }
                            catch { }
                            
                            GUILayout.FlexibleSpace();
                            
                            // 搜索按鈕
                            if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                            {
                                Selection.activeObject = cardSO;
                                EditorUtility.FocusProjectWindow();
                                EditorGUIUtility.PingObject(cardSO);
                            }
                            
                            EditorGUILayout.EndHorizontal();
                        }
                    }
                    
                    EditorGUILayout.EndScrollView();
                    EditorGUI.indentLevel--;
                }
            }
            else
            {
                EditorGUILayout.LabelField("CardPool 為空", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// 查找 GlobalInfoSO
        /// </summary>
        private void FindGlobalInfoSO()
        {
            if (Application.isPlaying)
            {
                if (DealEngine.Instance != null && DealEngine.Instance.GlobalInfoSO != null)
                {
                    targetGlobalInfoSO = DealEngine.Instance.GlobalInfoSO;
                    EditorUtility.DisplayDialog("成功", "已找到 DealEngine 的 GlobalInfoSO", "確定");
                    return;
                }
            }

            // 嘗試從資源中查找
            string[] guids = AssetDatabase.FindAssets("t:GlobalInfoSO");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                targetGlobalInfoSO = AssetDatabase.LoadAssetAtPath<GlobalInfoSO>(path);
                if (targetGlobalInfoSO != null)
                {
                    EditorUtility.DisplayDialog("成功", $"已找到 GlobalInfoSO: {targetGlobalInfoSO.name}", "確定");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("提示", "找不到 GlobalInfoSO，請手動選擇", "確定");
            }
        }

        /// <summary>
        /// 從 GlobalInfoSO 載入 State Machine
        /// </summary>
        private void LoadStateMachineFromGlobalInfo()
        {
            if (targetGlobalInfoSO == null)
            {
                EditorUtility.DisplayDialog("錯誤", "請先選擇 GlobalInfoSO", "確定");
                return;
            }

            if (targetGlobalInfoSO.StateMachine != null)
            {
                targetStateMachine = targetGlobalInfoSO.StateMachine;
                EditorUtility.DisplayDialog("成功", $"已從 GlobalInfoSO 載入 State Machine: {targetStateMachine.name}", "確定");
            }
            else
            {
                EditorUtility.DisplayDialog("提示", "GlobalInfoSO 中沒有設置 State Machine", "確定");
            }
        }

        /// <summary>
        /// 查找 State Machine
        /// </summary>
        private void FindStateMachine()
        {
            if (Application.isPlaying)
            {
                if (DealEngine.Instance != null && DealEngine.Instance.GlobalInfoSO != null && DealEngine.Instance.GlobalInfoSO.StateMachine != null)
                {
                    targetStateMachine = DealEngine.Instance.GlobalInfoSO.StateMachine;
                    EditorUtility.DisplayDialog("成功", "已找到 DealEngine 的 State Machine", "確定");
                    return;
                }
            }

            // 嘗試從資源中查找
            string[] guids = AssetDatabase.FindAssets("t:ScriptableStateMachine");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                targetStateMachine = AssetDatabase.LoadAssetAtPath<ScriptableStateMachine>(path);
                if (targetStateMachine != null)
                {
                    EditorUtility.DisplayDialog("成功", $"已找到 State Machine: {targetStateMachine.name}", "確定");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("提示", "找不到 State Machine，請手動選擇", "確定");
            }
        }

        /// <summary>
        /// 顯示 Transitions 資訊
        /// </summary>
        private void DrawTransitionsInfo()
        {
            if (transitionsProperty == null || !transitionsProperty.isArray)
            {
                EditorGUILayout.BeginVertical(sectionStyle);
                EditorGUILayout.HelpBox("無法讀取 Transitions 資訊", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.BeginVertical(sectionStyle);
            
            // 視圖切換
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"🔄 Transitions ({transitionsProperty.arraySize} 個)", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField("視圖:", GUILayout.Width(40));
            showNodeView = EditorGUILayout.Toggle(showNodeView, GUILayout.Width(20));
            EditorGUILayout.LabelField(showNodeView ? "節點圖 (GraphView)" : "列表", GUILayout.Width(150));
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);

            if (transitionsProperty.arraySize == 0)
            {
                EditorGUILayout.HelpBox("沒有 Transition", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            if (showNodeView)
            {
                // 使用 GraphView 顯示節點圖
                DrawGraphViewUI();
            }
            else
            {
                stateMachineScrollPos = EditorGUILayout.BeginScrollView(stateMachineScrollPos, GUILayout.Height(400));

                for (int i = 0; i < transitionsProperty.arraySize; i++)
                {
                    var transitionProperty = transitionsProperty.GetArrayElementAtIndex(i);
                    DrawTransitionDetails(i, transitionProperty);
                }

                EditorGUILayout.EndScrollView();
            }
            
            EditorGUILayout.EndVertical();

            serializedStateMachine.ApplyModifiedProperties();
        }

        /// <summary>
        /// 顯示 GraphView 節點視圖（使用 UIElements）- 自適應窗口大小
        /// </summary>
        private void DrawGraphViewUI()
        {
            // 確保 rootVisualElement 已初始化
            if (rootVisualElement == null)
            {
                EditorGUILayout.HelpBox("正在初始化 GraphView...", MessageType.Info);
                return;
            }
            
            // 使用 ExpandHeight 讓容器區域自適應剩餘空間
            var containerRect = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            
            // 如果容器區域太小，使用最小高度
            if (containerRect.height < 200)
            {
                containerRect.height = 200;
            }
            
            // 創建或更新 GraphView（只在第一次創建）
            if (graphView == null)
            {
                graphView = new FSMGraphView();
                graphView.name = "FSMGraphView";
                // 設置 GraphView 只在指定區域內顯示
                graphView.style.position = UnityEngine.UIElements.Position.Absolute;
                
                // 添加 Graph Inspector 側邊欄
                var inspector = graphView.GetGraphInspector();
                inspector.style.position = UnityEngine.UIElements.Position.Absolute;
                inspector.style.right = 0;
                inspector.style.top = 0;
                inspector.style.bottom = 0;
                rootVisualElement.Add(inspector);
                
                rootVisualElement.Add(graphView);
            }
            
            // 更新 GraphView 的位置和大小以匹配容器區域（為 Inspector 預留空間）
            float inspectorWidth = 300f;
            graphView.style.left = containerRect.x;
            graphView.style.top = containerRect.y;
            graphView.style.width = containerRect.width - inspectorWidth;
            graphView.style.height = containerRect.height;
            
            // 更新 Inspector 位置和大小
            var graphInspectorPanel = graphView.GetGraphInspector();
            graphInspectorPanel.style.left = containerRect.x + containerRect.width - inspectorWidth;
            graphInspectorPanel.style.top = containerRect.y;
            graphInspectorPanel.style.width = inspectorWidth;
            graphInspectorPanel.style.height = containerRect.height;
            
            // 更新 State Machine（只在 State Machine 改變時重新加載）
            if (targetStateMachine != null)
            {
                if (graphView.stateMachine != targetStateMachine)
                {
                    graphView.LoadStateMachine(targetStateMachine);
                }
            }
            else if (graphView.stateMachine != null)
            {
                // 如果 State Machine 被清空，清除圖表
                graphView.LoadStateMachine(null);
            }
        }

        /// <summary>
        /// Transition 資訊結構
        /// </summary>
        private struct StateTransitionInfo
        {
            public ScriptableState OriginState;
            public ScriptableState TrueState;
            public ScriptableState FalseState;
            public int ConditionCount;
        }

        /// <summary>
        /// 顯示單個 Transition 的詳細資訊
        /// </summary>
        private void DrawTransitionDetails(int index, SerializedProperty transitionProperty)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Transition 標題和折疊控制
            if (!transitionExpanded.ContainsKey(index))
            {
                transitionExpanded[index] = false; // 預設收合
            }

            EditorGUILayout.BeginHorizontal();
            transitionExpanded[index] = EditorGUILayout.Foldout(transitionExpanded[index], 
                $"Transition [{index}]", true);
            EditorGUILayout.EndHorizontal();

            if (transitionExpanded[index])
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.Space(3);

                // OriginState
                var originStateProperty = transitionProperty.FindPropertyRelative("OriginState");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("來源狀態:", GUILayout.Width(100));
                EditorGUILayout.PropertyField(originStateProperty, GUIContent.none);
                if (originStateProperty.objectReferenceValue != null)
                {
                    if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                    {
                        Selection.activeObject = originStateProperty.objectReferenceValue;
                        EditorUtility.FocusProjectWindow();
                        EditorGUIUtility.PingObject(originStateProperty.objectReferenceValue);
                    }
                }
                EditorGUILayout.EndHorizontal();

                // Conditions
                var conditionsProperty = transitionProperty.FindPropertyRelative("Conditions");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"條件 ({conditionsProperty.arraySize} 個):", GUILayout.Width(100));
                EditorGUILayout.EndHorizontal();

                if (conditionsProperty.arraySize > 0)
                {
                    EditorGUI.indentLevel++;
                    for (int j = 0; j < conditionsProperty.arraySize; j++)
                    {
                        var conditionProperty = conditionsProperty.GetArrayElementAtIndex(j);
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField($"  [{j}]", GUILayout.Width(40));
                        EditorGUILayout.PropertyField(conditionProperty, GUIContent.none);
                        if (conditionProperty.objectReferenceValue != null)
                        {
                            if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                            {
                                Selection.activeObject = conditionProperty.objectReferenceValue;
                                EditorUtility.FocusProjectWindow();
                                EditorGUIUtility.PingObject(conditionProperty.objectReferenceValue);
                            }
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                    EditorGUI.indentLevel--;
                }
                else
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.LabelField("  (無條件)", EditorStyles.miniLabel);
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.Space(3);

                // TrueState
                var trueStateProperty = transitionProperty.FindPropertyRelative("TrueState");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("True 狀態:", GUILayout.Width(100));
                EditorGUILayout.PropertyField(trueStateProperty, GUIContent.none);
                if (trueStateProperty.objectReferenceValue != null)
                {
                    if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                    {
                        Selection.activeObject = trueStateProperty.objectReferenceValue;
                        EditorUtility.FocusProjectWindow();
                        EditorGUIUtility.PingObject(trueStateProperty.objectReferenceValue);
                    }
                }
                EditorGUILayout.EndHorizontal();

                // FalseState
                var falseStateProperty = transitionProperty.FindPropertyRelative("FalseState");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("False 狀態:", GUILayout.Width(100));
                EditorGUILayout.PropertyField(falseStateProperty, GUIContent.none);
                if (falseStateProperty.objectReferenceValue != null)
                {
                    if (GUILayout.Button("🔍", GUILayout.Width(30), GUILayout.Height(20)))
                    {
                        Selection.activeObject = falseStateProperty.objectReferenceValue;
                        EditorUtility.FocusProjectWindow();
                        EditorGUIUtility.PingObject(falseStateProperty.objectReferenceValue);
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(3);
        }
    }
}
#endif
