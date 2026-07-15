#if UNITY_EDITOR
using UnityEditor;
#if UNITY_6000_OR_NEWER
using UnityEditor.GraphView;
#else
using UnityEditor.Experimental.GraphView;
#endif
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Core.Editor
{
    /// <summary>
    /// FSM Graph View - 使用 GraphView API 繪製狀態機節點圖
    /// </summary>
    public class FSMGraphView : GraphView
    {
        public ScriptableStateMachine stateMachine { get; private set; }
        private Dictionary<ScriptableState, StateNode> stateNodes = new Dictionary<ScriptableState, StateNode>();
        
        // Graph Inspector 側邊欄
        private VisualElement graphInspector;
        private Label inspectorTitle;
        private VisualElement inspectorContent;
        private StateNode selectedNode;
        
        public FSMGraphView()
        {
            // 設置樣式
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            
            // 添加網格背景
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
            
            // 添加縮放
            this.AddManipulator(new ContentZoomer());
            
            // 設置背景
            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();
            
            // 設置樣式表（如果存在）
            var styleSheet = Resources.Load<StyleSheet>("GraphViewStyles");
            if (styleSheet != null)
            {
                styleSheets.Add(styleSheet);
            }
            
            // GraphView 自動支持滾動和縮放
            
            // 創建 Graph Inspector 側邊欄
            CreateGraphInspector();

            // 節點拖曳結束時保存版面
            graphViewChanged += change =>
            {
                if (change.movedElements != null && change.movedElements.Count > 0)
                    SaveLayout();
                return change;
            };

            // 左上角浮動工具列：自動排版 / 縮放至全圖
            var toolbar = new VisualElement();
            toolbar.style.position = Position.Absolute;
            toolbar.style.top = 6; toolbar.style.left = 6;
            toolbar.style.flexDirection = FlexDirection.Row;
            var autoBtn = new Button(() => { ClearSavedLayout(); LoadStateMachine(stateMachine); }) { text = "自動排版" };
            var fitBtn = new Button(() => FrameAll()) { text = "縮放至全圖" };
            foreach (var b in new[] { autoBtn, fitBtn }) { b.style.fontSize = 11; toolbar.Add(b); }
            Add(toolbar);
        }

        // ---------- 版面持久化（per-FSM，EditorPrefs，key = 資產 GUID） ----------

        [System.Serializable] private class LayoutEntry { public string state; public float x; public float y; }
        [System.Serializable] private class LayoutData { public List<LayoutEntry> entries = new List<LayoutEntry>(); }

        private string LayoutKey(ScriptableStateMachine sm)
        {
            var path = AssetDatabase.GetAssetPath(sm);
            var guid = string.IsNullOrEmpty(path) ? sm.name : AssetDatabase.AssetPathToGUID(path);
            return $"DEAL.FSMGraph.Layout.{guid}";
        }

        private void SaveLayout()
        {
            if (stateMachine == null) return;
            var data = new LayoutData();
            foreach (var kv in stateNodes)
            {
                var r = kv.Value.GetPosition();
                data.entries.Add(new LayoutEntry { state = kv.Key.name, x = r.x, y = r.y });
            }
            EditorPrefs.SetString(LayoutKey(stateMachine), JsonUtility.ToJson(data));
        }

        private void ApplySavedLayout(ScriptableStateMachine sm, Dictionary<ScriptableState, Rect> positions)
        {
            var json = EditorPrefs.GetString(LayoutKey(sm), null);
            if (string.IsNullOrEmpty(json)) return;
            var data = JsonUtility.FromJson<LayoutData>(json);
            if (data?.entries == null) return;
            var byName = new Dictionary<string, Vector2>();
            foreach (var e in data.entries) byName[e.state] = new Vector2(e.x, e.y);
            var keys = positions.Keys.ToList();
            foreach (var s in keys)
                if (byName.TryGetValue(s.name, out var pos))
                    positions[s] = new Rect(pos.x, pos.y, positions[s].width, positions[s].height);
            // 沒存過的新 state 保留自動佈局位置
        }

        private void ClearSavedLayout()
        {
            if (stateMachine != null) EditorPrefs.DeleteKey(LayoutKey(stateMachine));
        }
        
        /// <summary>
        /// 創建 Graph Inspector 側邊欄
        /// </summary>
        private void CreateGraphInspector()
        {
            graphInspector = new VisualElement();
            graphInspector.name = "GraphInspector";
            graphInspector.style.width = 300;
            graphInspector.style.backgroundColor = new Color(0.22f, 0.22f, 0.22f);
            graphInspector.style.borderLeftWidth = 1;
            graphInspector.style.borderLeftColor = new Color(0.3f, 0.3f, 0.3f);
            
            // 標題
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.paddingLeft = 10;
            header.style.paddingTop = 5;
            header.style.paddingBottom = 5;
            header.style.backgroundColor = new Color(0.18f, 0.18f, 0.18f);
            
            inspectorTitle = new Label("Graph Inspector");
            inspectorTitle.style.fontSize = 12;
            inspectorTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            inspectorTitle.style.color = Color.white;
            header.Add(inspectorTitle);
            
            graphInspector.Add(header);
            
            // 內容區域
            inspectorContent = new VisualElement();
            inspectorContent.style.flexGrow = 1;
            inspectorContent.style.overflow = Overflow.Hidden;
            
            var scrollView = new ScrollView();
            scrollView.contentContainer.style.paddingLeft = 10;
            scrollView.contentContainer.style.paddingRight = 10;
            scrollView.contentContainer.style.paddingTop = 10;
            scrollView.contentContainer.style.paddingBottom = 10;
            scrollView.Add(inspectorContent);
            
            graphInspector.Add(scrollView);
            
            // 初始顯示提示
            ShowEmptyInspector();
        }
        
        /// <summary>
        /// 顯示空的 Inspector（無選中節點）
        /// </summary>
        private void ShowEmptyInspector()
        {
            inspectorContent.Clear();
            
            var emptyLabel = new Label("選中一個節點以查看詳細資訊");
            emptyLabel.style.fontSize = 11;
            emptyLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
            emptyLabel.style.marginTop = 20;
            emptyLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            inspectorContent.Add(emptyLabel);
        }
        
        /// <summary>
        /// 顯示節點的詳細資訊
        /// </summary>
        private void ShowNodeInspector(StateNode node)
        {
            inspectorContent.Clear();
            selectedNode = node;
            
            if (node == null || node.State == null)
            {
                ShowEmptyInspector();
                return;
            }
            
            var state = node.State;
            var serializedObject = new SerializedObject(state);
            
            // 節點標題
            var nodeTitle = new Label(state.name);
            nodeTitle.style.fontSize = 14;
            nodeTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            nodeTitle.style.color = Color.white;
            nodeTitle.style.marginBottom = 10;
            inspectorContent.Add(nodeTitle);
            
            // Entry Actions
            var entryActionsProp = serializedObject.FindProperty("entryActions");
            AddActionsSection(inspectorContent, "Entry Actions", entryActionsProp, Color.green);
            
            // Exit Actions
            var exitActionsProp = serializedObject.FindProperty("exitActions");
            AddActionsSection(inspectorContent, "Exit Actions", exitActionsProp, Color.red);
            
            // Update Actions
            var updateActionsProp = serializedObject.FindProperty("updateActions");
            AddActionsSection(inspectorContent, "Update Actions", updateActionsProp, Color.blue);
            
            // Asset 資訊
            AddAssetInfoSection(inspectorContent, state);
        }
        
        /// <summary>
        /// 添加 Actions 區塊
        /// </summary>
        private void AddActionsSection(VisualElement parent, string title, SerializedProperty actionsProp, Color color)
        {
            var section = new VisualElement();
            section.style.marginTop = 10;
            section.style.marginBottom = 10;
            section.style.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
            section.style.paddingTop = 8;
            section.style.paddingBottom = 8;
            section.style.paddingLeft = 8;
            section.style.paddingRight = 8;
            section.style.borderLeftWidth = 3;
            section.style.borderLeftColor = color;
            
            // 標題
            var titleLabel = new Label($"{title} ({(actionsProp != null && actionsProp.isArray ? actionsProp.arraySize : 0)})");
            titleLabel.style.fontSize = 12;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.color = Color.white;
            titleLabel.style.marginBottom = 5;
            section.Add(titleLabel);
            
            // Actions 列表
            if (actionsProp != null && actionsProp.isArray && actionsProp.arraySize > 0)
            {
                for (int i = 0; i < actionsProp.arraySize; i++)
                {
                    var actionProp = actionsProp.GetArrayElementAtIndex(i);
                    var actionObj = actionProp.objectReferenceValue;
                    
                    var actionItem = new VisualElement();
                    actionItem.style.flexDirection = FlexDirection.Row;
                    actionItem.style.marginTop = 3;
                    actionItem.style.marginBottom = 3;
                    
                    var indexLabel = new Label($"[{i}]");
                    indexLabel.style.fontSize = 10;
                    indexLabel.style.color = new Color(0.6f, 0.6f, 0.6f);
                    indexLabel.style.width = 30;
                    actionItem.Add(indexLabel);
                    
                    var actionName = new Label(actionObj != null ? actionObj.name : "null");
                    actionName.style.fontSize = 10;
                    actionName.style.color = Color.white;
                    actionName.style.flexGrow = 1;
                    actionItem.Add(actionName);
                    
                    // 查看按鈕
                    if (actionObj != null)
                    {
                        var viewButton = new Button(() =>
                        {
                            Selection.activeObject = actionObj;
                            EditorUtility.FocusProjectWindow();
                            EditorGUIUtility.PingObject(actionObj);
                        })
                        {
                            text = "🔍"
                        };
                        viewButton.style.width = 25;
                        viewButton.style.height = 18;
                        viewButton.style.fontSize = 10;
                        actionItem.Add(viewButton);
                    }
                    
                    section.Add(actionItem);
                }
            }
            else
            {
                var emptyLabel = new Label("(無 Actions)");
                emptyLabel.style.fontSize = 10;
                emptyLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                emptyLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
                section.Add(emptyLabel);
            }
            
            parent.Add(section);
        }
        
        /// <summary>
        /// 顯示 Transition 的詳細資訊
        /// </summary>
        private void ShowTransitionInspector(TransitionInfo transition)
        {
            inspectorContent.Clear();
            selectedNode = null;
            
            // Transition 標題
            var transitionTitle = new Label($"Transition: {(transition.IsTrueTransition ? "True" : "False")}");
            transitionTitle.style.fontSize = 14;
            transitionTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            transitionTitle.style.color = transition.IsTrueTransition ? Color.green : Color.red;
            transitionTitle.style.marginBottom = 10;
            inspectorContent.Add(transitionTitle);
            
            // Origin State
            var originSection = new VisualElement();
            originSection.style.marginBottom = 10;
            originSection.style.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
            originSection.style.paddingTop = 8;
            originSection.style.paddingBottom = 8;
            originSection.style.paddingLeft = 8;
            originSection.style.paddingRight = 8;
            
            var originLabel = new Label("來源狀態 (Origin State)");
            originLabel.style.fontSize = 12;
            originLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            originLabel.style.color = Color.white;
            originLabel.style.marginBottom = 5;
            originSection.Add(originLabel);
            
            if (transition.OriginState != null)
            {
                var originItem = CreateStateItem(transition.OriginState);
                originSection.Add(originItem);
            }
            else
            {
                var emptyLabel = new Label("(無)");
                emptyLabel.style.fontSize = 10;
                emptyLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                originSection.Add(emptyLabel);
            }
            
            inspectorContent.Add(originSection);
            
            // Target State
            var targetState = transition.IsTrueTransition ? transition.TrueState : transition.FalseState;
            var targetSection = new VisualElement();
            targetSection.style.marginBottom = 10;
            targetSection.style.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
            targetSection.style.paddingTop = 8;
            targetSection.style.paddingBottom = 8;
            targetSection.style.paddingLeft = 8;
            targetSection.style.paddingRight = 8;
            targetSection.style.borderLeftWidth = 3;
            targetSection.style.borderLeftColor = transition.IsTrueTransition ? Color.green : Color.red;
            
            var targetLabel = new Label($"目標狀態 ({(transition.IsTrueTransition ? "True" : "False")} State)");
            targetLabel.style.fontSize = 12;
            targetLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            targetLabel.style.color = Color.white;
            targetLabel.style.marginBottom = 5;
            targetSection.Add(targetLabel);
            
            if (targetState != null)
            {
                var targetItem = CreateStateItem(targetState);
                targetSection.Add(targetItem);
            }
            else
            {
                var emptyLabel = new Label("(無)");
                emptyLabel.style.fontSize = 10;
                emptyLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                targetSection.Add(emptyLabel);
            }
            
            inspectorContent.Add(targetSection);
            
            // Conditions
            AddConditionsSection(inspectorContent, transition.Conditions);
        }
        
        /// <summary>
        /// 創建 State 項目（帶查看按鈕）
        /// </summary>
        private VisualElement CreateStateItem(ScriptableState state)
        {
            var item = new VisualElement();
            item.style.flexDirection = FlexDirection.Row;
            item.style.marginTop = 3;
            
            var stateName = new Label(state.name);
            stateName.style.fontSize = 10;
            stateName.style.color = Color.white;
            stateName.style.flexGrow = 1;
            item.Add(stateName);
            
            var viewButton = new Button(() =>
            {
                Selection.activeObject = state;
                EditorUtility.FocusProjectWindow();
                EditorGUIUtility.PingObject(state);
            })
            {
                text = "🔍"
            };
            viewButton.style.width = 25;
            viewButton.style.height = 18;
            viewButton.style.fontSize = 10;
            item.Add(viewButton);
            
            return item;
        }
        
        /// <summary>
        /// 添加 Conditions 區塊
        /// </summary>
        private void AddConditionsSection(VisualElement parent, ScriptableCondition[] conditions)
        {
            var section = new VisualElement();
            section.style.marginTop = 10;
            section.style.marginBottom = 10;
            section.style.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
            section.style.paddingTop = 8;
            section.style.paddingBottom = 8;
            section.style.paddingLeft = 8;
            section.style.paddingRight = 8;
            section.style.borderLeftWidth = 3;
            section.style.borderLeftColor = Color.yellow;
            
            // 標題
            var titleLabel = new Label($"Conditions ({(conditions != null ? conditions.Length : 0)})");
            titleLabel.style.fontSize = 12;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.color = Color.white;
            titleLabel.style.marginBottom = 5;
            section.Add(titleLabel);
            
            // Conditions 列表
            if (conditions != null && conditions.Length > 0)
            {
                for (int i = 0; i < conditions.Length; i++)
                {
                    var condition = conditions[i];
                    
                    var conditionItem = new VisualElement();
                    conditionItem.style.flexDirection = FlexDirection.Row;
                    conditionItem.style.marginTop = 3;
                    conditionItem.style.marginBottom = 3;
                    
                    var indexLabel = new Label($"[{i}]");
                    indexLabel.style.fontSize = 10;
                    indexLabel.style.color = new Color(0.6f, 0.6f, 0.6f);
                    indexLabel.style.width = 30;
                    conditionItem.Add(indexLabel);
                    
                    var conditionName = new Label(condition != null ? condition.name : "null");
                    conditionName.style.fontSize = 10;
                    conditionName.style.color = Color.white;
                    conditionName.style.flexGrow = 1;
                    conditionItem.Add(conditionName);
                    
                    // 查看按鈕
                    if (condition != null)
                    {
                        var viewButton = new Button(() =>
                        {
                            Selection.activeObject = condition;
                            EditorUtility.FocusProjectWindow();
                            EditorGUIUtility.PingObject(condition);
                        })
                        {
                            text = "🔍"
                        };
                        viewButton.style.width = 25;
                        viewButton.style.height = 18;
                        viewButton.style.fontSize = 10;
                        conditionItem.Add(viewButton);
                    }
                    
                    section.Add(conditionItem);
                }
            }
            else
            {
                var emptyLabel = new Label("(無條件)");
                emptyLabel.style.fontSize = 10;
                emptyLabel.style.color = new Color(0.5f, 0.5f, 0.5f);
                emptyLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
                section.Add(emptyLabel);
            }
            
            parent.Add(section);
        }
        
        /// <summary>
        /// 添加 Asset 資訊區塊
        /// </summary>
        private void AddAssetInfoSection(VisualElement parent, ScriptableState state)
        {
            var section = new VisualElement();
            section.style.marginTop = 10;
            section.style.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
            section.style.paddingTop = 8;
            section.style.paddingBottom = 8;
            section.style.paddingLeft = 8;
            section.style.paddingRight = 8;
            
            var titleLabel = new Label("Asset 資訊");
            titleLabel.style.fontSize = 12;
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.color = Color.white;
            titleLabel.style.marginBottom = 5;
            section.Add(titleLabel);
            
            var assetPath = AssetDatabase.GetAssetPath(state);
            if (!string.IsNullOrEmpty(assetPath))
            {
                var pathLabel = new Label(assetPath);
                pathLabel.style.fontSize = 9;
                pathLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
                pathLabel.style.whiteSpace = WhiteSpace.Normal;
                section.Add(pathLabel);
            }
            
            parent.Add(section);
        }
        
        /// <summary>
        /// 更新 Inspector（根據當前選擇）
        /// </summary>
        public void UpdateInspector()
        {
            var currentSelection = selection;
            if (currentSelection == null || currentSelection.Count == 0)
            {
                ShowEmptyInspector();
                selectedNode = null;
                return;
            }
            
            // 優先查找選中的 Edge（連線）
            Edge selectedEdge = null;
            foreach (var element in currentSelection)
            {
                if (element is Edge edge && edgeToTransition.ContainsKey(edge))
                {
                    selectedEdge = edge;
                    break;
                }
            }
            
            if (selectedEdge != null)
            {
                // 顯示 Transition 詳細資訊
                ShowTransitionInspector(edgeToTransition[selectedEdge]);
                selectedNode = null;
                return;
            }
            
            // 查找選中的 StateNode
            StateNode node = null;
            foreach (var element in currentSelection)
            {
                if (element is StateNode stateNode)
                {
                    node = stateNode;
                    break;
                }
            }
            
            if (node != null)
            {
                ShowNodeInspector(node);
            }
            else
            {
                ShowEmptyInspector();
            }
        }
        
        /// <summary>
        /// 重寫選擇變化處理
        /// </summary>
        public override void AddToSelection(ISelectable selectable)
        {
            base.AddToSelection(selectable);
            UpdateInspector();
        }
        
        public override void RemoveFromSelection(ISelectable selectable)
        {
            base.RemoveFromSelection(selectable);
            UpdateInspector();
        }
        
        public override void ClearSelection()
        {
            base.ClearSelection();
            UpdateInspector();
        }
        
        /// <summary>
        /// 獲取 Graph Inspector（供外部添加）
        /// </summary>
        public VisualElement GetGraphInspector()
        {
            return graphInspector;
        }
        
        public void LoadStateMachine(ScriptableStateMachine sm)
        {
            stateMachine = sm;
            ClearGraph();
            
            if (sm == null) 
            {
                DealLogger.Log(LogCategory.FSM, "FSMGraphView: StateMachine is null");
                return;
            }
            
            // 獲取 SerializedObject 來讀取 transitions
            var serializedObject = new SerializedObject(sm);
            var transitionsProperty = serializedObject.FindProperty("transitions");
            
            if (transitionsProperty == null || !transitionsProperty.isArray)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"FSMGraphView: transitionsProperty is null or not array. transitionsProperty={transitionsProperty}");
                return;
            }
            
            DealLogger.Log(LogCategory.FSM, $"FSMGraphView: Loading StateMachine '{sm.name}' with {transitionsProperty.arraySize} transitions");
            
            // 收集所有唯一的 State
            HashSet<ScriptableState> allStates = new HashSet<ScriptableState>();
            List<TransitionInfo> transitions = new List<TransitionInfo>();
            
            for (int i = 0; i < transitionsProperty.arraySize; i++)
            {
                var transitionProperty = transitionsProperty.GetArrayElementAtIndex(i);
                var originState = transitionProperty.FindPropertyRelative("OriginState").objectReferenceValue as ScriptableState;
                var trueState = transitionProperty.FindPropertyRelative("TrueState").objectReferenceValue as ScriptableState;
                var falseState = transitionProperty.FindPropertyRelative("FalseState").objectReferenceValue as ScriptableState;
                var conditionsProperty = transitionProperty.FindPropertyRelative("Conditions");
                
                if (originState != null) allStates.Add(originState);
                if (trueState != null) allStates.Add(trueState);
                if (falseState != null) allStates.Add(falseState);
                
                // 讀取 Conditions 數組
                ScriptableCondition[] conditions = null;
                if (conditionsProperty != null && conditionsProperty.isArray)
                {
                    conditions = new ScriptableCondition[conditionsProperty.arraySize];
                    for (int j = 0; j < conditionsProperty.arraySize; j++)
                    {
                        conditions[j] = conditionsProperty.GetArrayElementAtIndex(j).objectReferenceValue as ScriptableCondition;
                    }
                }
                
                transitions.Add(new TransitionInfo
                {
                    OriginState = originState,
                    TrueState = trueState,
                    FalseState = falseState,
                    Conditions = conditions ?? new ScriptableCondition[0],
                    IsTrueTransition = true // 會在創建連線時設置
                });
            }
            
            // 創建節點
            var statesList = allStates.ToList();
            DealLogger.Log(LogCategory.FSM, $"FSMGraphView: Creating {statesList.Count} state nodes");

            // 佈局優先序：使用者手動排過的版面（per-FSM 持久化）＞ 自動分層佈局。
            // 自動佈局只是起點；手動拖曳後的位置才是真相（「自動排版」按鈕可重設）。
            var positions = ComputeLayeredLayout(statesList, transitions, sm.InitialState);
            ApplySavedLayout(sm, positions);

            for (int i = 0; i < statesList.Count; i++)
            {
                var state = statesList[i];
                var node = new StateNode(state, i, sm.InitialState == state);
                node.SetPosition(positions[state]);

                stateNodes[state] = node;
                AddElement(node);
            }
            
            // 設置內容邊界，確保可以滾動查看所有節點
            this.schedule.Execute(() =>
            {
                // 確保所有節點都在視圖範圍內
                FrameAll();
            }).ExecuteLater(200);
            
            // 創建連線
            foreach (var transition in transitions)
            {
                if (transition.OriginState == null) continue;
                
                if (!stateNodes.ContainsKey(transition.OriginState)) continue;
                
                var originNode = stateNodes[transition.OriginState];
                
                // True 連線（綠色）
                if (transition.TrueState != null && stateNodes.ContainsKey(transition.TrueState))
                {
                    var targetNode = stateNodes[transition.TrueState];
                    
                    var edge = ConnectDirect(originNode, targetNode);
                    
                    if (edge == null)
                    {
                        DealLogger.LogWarning(LogCategory.FSM, "FSMGraphView: Failed to create edge");
                        continue;
                    }
                    
                    // 設置可選中
                    edge.capabilities |= Capabilities.Selectable | Capabilities.Deletable;
                    
                    // 添加 Edge 到 GraphView
                    AddElement(edge);
                    
                    // 設置連線樣式和顏色（在添加後設置，確保 edgeControl 已創建）
                    if (edge.edgeControl != null)
                    {
                        edge.edgeControl.inputColor = Color.green;
                        edge.edgeControl.outputColor = Color.green;
                        edge.edgeControl.fromCapColor = Color.green;
                        edge.edgeControl.toCapColor = Color.green;
                        edge.edgeControl.edgeWidth = 3;
                    }
                    
                    // 存儲 Transition 信息
                    var transitionInfo = new TransitionInfo
                    {
                        OriginState = transition.OriginState,
                        TrueState = transition.TrueState,
                        FalseState = transition.FalseState,
                        Conditions = transition.Conditions,
                        IsTrueTransition = true
                    };
                    edgeToTransition[edge] = transitionInfo;
                }
                
                // False 連線（紅色）
                if (transition.FalseState != null && stateNodes.ContainsKey(transition.FalseState))
                {
                    var targetNode = stateNodes[transition.FalseState];
                    
                    var edge = ConnectDirect(originNode, targetNode);
                    
                    if (edge == null)
                    {
                        DealLogger.LogWarning(LogCategory.FSM, "FSMGraphView: Failed to create edge");
                        continue;
                    }
                    
                    // 設置可選中
                    edge.capabilities |= Capabilities.Selectable | Capabilities.Deletable;
                    
                    // 添加 Edge 到 GraphView
                    AddElement(edge);
                    
                    // 設置連線樣式和顏色（在添加後設置，確保 edgeControl 已創建）
                    if (edge.edgeControl != null)
                    {
                        edge.edgeControl.inputColor = Color.red;
                        edge.edgeControl.outputColor = Color.red;
                        edge.edgeControl.fromCapColor = Color.red;
                        edge.edgeControl.toCapColor = Color.red;
                        edge.edgeControl.edgeWidth = 3;
                    }
                    
                    // 存儲 Transition 信息
                    var transitionInfo = new TransitionInfo
                    {
                        OriginState = transition.OriginState,
                        TrueState = transition.TrueState,
                        FalseState = transition.FalseState,
                        Conditions = transition.Conditions,
                        IsTrueTransition = false
                    };
                    edgeToTransition[edge] = transitionInfo;
                }
            }
        }

        private static Edge ConnectDirect(StateNode origin, StateNode target)
        {
            if (origin.OutputPort == null || target.InputPort == null)
            {
                DealLogger.LogWarning(LogCategory.FSM, "FSMGraphView: edge ports not initialized");
                return null;
            }
            return origin.OutputPort.ConnectTo<RoutedEdge>(target.InputPort);
        }

        /// <summary>
        /// 固定端點切線方向的 Edge：線永遠從 Out 向右離開、從左進入 In。
        /// 目標在來源右側 → 用預設曲線；目標在左側（回邊）→ 加強水平切線並往
        /// 垂直方向拱起，讓曲線繞過節點帶，而不是預設那種折回節點背後的緊 S 形。
        /// </summary>
        private class RoutedEdge : Edge
        {
            protected override EdgeControl CreateEdgeControl() => new RoutedEdgeControl();
        }

        private class RoutedEdgeControl : EdgeControl
        {
            // Unity 6 的 EdgeControl 走「直線段」渲染分支（把 4 個控制點直接連成折線），
            // 所以光改控制點永遠是折線。這裡接管 UpdateRenderPoints：以控制點取樣出
            // 平滑三次貝茲曲線，覆寫進私有的 m_RenderPoints（反射；失敗則保持原行為）。
            private static readonly System.Reflection.FieldInfo RenderPointsField =
                typeof(EdgeControl).GetField("m_RenderPoints",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            protected override void ComputeControlPoints()
            {
                base.ComputeControlPoints();
                var pts = controlPoints;
                if (pts == null || pts.Length != 4) return;

                var from = pts[0];
                var to = pts[3];
                float dx = to.x - from.x;
                float dy = to.y - from.y;

                // 端點切線固定：Out 向右離開、In 從左進入。
                // 切線長度隨「兩端點的整體距離」放大（不只水平距離）——垂直落差大的連線
                // 才會以寬闊的圓弧繞行（大方地繞遠路），而不是短把手硬拗出銳角。
                float dist = new Vector2(dx, dy).magnitude;
                float k = Mathf.Clamp(dist * 0.5f, 70f, 360f);
                if (dx >= 0f)
                {
                    pts[1] = from + Vector2.right * k;
                    pts[2] = to + Vector2.left * k;
                }
                else if (Mathf.Abs(dy) < 130f)
                {
                    // 近乎同高的回邊：S 形會貼著節點帶穿過中間的方塊。
                    // 改走「彩虹弧」——兩端把手一起向上拱，弧線抬離節點帶繞過去，
                    // 距離越遠拱得越高。
                    float arc = Mathf.Clamp(Mathf.Abs(dx) * 0.25f + 60f, 110f, 330f);
                    pts[1] = from + new Vector2(k, -arc);
                    pts[2] = to + new Vector2(-k, -arc);
                }
                else
                {
                    // 高低差明顯的回邊：出發把手往行進方向偏（目標在下→先向下），
                    // 進場把手偏向「來的那一側」（目標在下→從上方進場），
                    // 曲線自然地一路彎進 In，而不是先沉到目標下方再折回來。
                    float bow = Mathf.Clamp(Mathf.Abs(dy) * 0.25f + 30f, 40f, 220f) * (dy >= 0f ? 1f : -1f);
                    pts[1] = from + new Vector2(k, bow);
                    pts[2] = to + new Vector2(-k, -bow);
                }
            }

            protected override void UpdateRenderPoints()
            {
                base.UpdateRenderPoints();
                if (RenderPointsField == null || parent == null) return;
                var pts = controlPoints;
                if (pts == null || pts.Length != 4) return;
                var rp = RenderPointsField.GetValue(this) as List<Vector2>;
                if (rp == null) return;

                rp.Clear();
                const int samples = 28;
                for (int i = 0; i <= samples; i++)
                {
                    float u = i / (float)samples;
                    float v = 1f - u;
                    Vector2 pos = v * v * v * pts[0]
                                + 3f * v * v * u * pts[1]
                                + 3f * v * u * u * pts[2]
                                + u * u * u * pts[3];
                    rp.Add(parent.ChangeCoordinatesTo(this, pos));
                }
                // 不可在這裡 MarkDirtyRepaint：UpdateRenderPoints 是在 DrawEdge（渲染回呼）
                // 中被呼叫的，渲染期間禁止標記 dirty；本次寫入的點就是本次描繪用的點。
            }
        }

        /// <summary>
        /// 分層流向佈局（簡化版 Sugiyama）：
        /// 1) 從 InitialState 沿轉換方向 BFS，為每個 state 指定「層」（水平欄位；回邊不改層）。
        /// 2) 不可達的 state 排到最後一層。
        /// 3) 同層內做前驅重心（barycenter）排序，減少連線交叉。
        /// 4) 每層垂直置中。回傳每個 state 的節點 Rect。
        /// </summary>
        private static Dictionary<ScriptableState, Rect> ComputeLayeredLayout(
            List<ScriptableState> states, List<TransitionInfo> transitions, ScriptableState initialState)
        {
            const float spacingX = 250f;
            const float spacingY = 165f;
            const float nodeWidth = 220f;
            const float nodeHeight = 140f;
            const float margin = 50f;

            if (states.Count == 0) return new Dictionary<ScriptableState, Rect>();

            // 鄰接表（忽略自環）
            var successors = new Dictionary<ScriptableState, List<ScriptableState>>();
            foreach (var s in states) successors[s] = new List<ScriptableState>();
            foreach (var t in transitions)
            {
                if (t.OriginState == null) continue;
                if (t.TrueState != null && t.TrueState != t.OriginState) successors[t.OriginState].Add(t.TrueState);
                if (t.FalseState != null && t.FalseState != t.OriginState) successors[t.OriginState].Add(t.FalseState);
            }

            // 1) BFS 分層
            var layerOf = new Dictionary<ScriptableState, int>();
            var queue = new Queue<ScriptableState>();
            if (initialState != null && successors.ContainsKey(initialState))
            {
                layerOf[initialState] = 0;
                queue.Enqueue(initialState);
            }
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var next in successors[cur])
                {
                    if (layerOf.ContainsKey(next)) continue; // 已分層（含回邊）不動
                    layerOf[next] = layerOf[cur] + 1;
                    queue.Enqueue(next);
                }
            }

            // 2) 不可達的 state 放最後一層
            int maxLayer = layerOf.Count > 0 ? layerOf.Values.Max() : 0;
            foreach (var s in states)
                if (!layerOf.ContainsKey(s))
                    layerOf[s] = maxLayer + 1;
            maxLayer = layerOf.Values.Max();

            var layers = new List<List<ScriptableState>>();
            for (int l = 0; l <= maxLayer; l++)
                layers.Add(states.Where(s => layerOf[s] == l).OrderBy(s => s.name).ToList());

            // 3) 前驅重心排序（由左至右一次掃描即可大幅減少交叉）
            var predecessors = new Dictionary<ScriptableState, List<ScriptableState>>();
            foreach (var s in states) predecessors[s] = new List<ScriptableState>();
            foreach (var kv in successors)
                foreach (var next in kv.Value)
                    predecessors[next].Add(kv.Key);

            for (int l = 1; l <= maxLayer; l++)
            {
                var prevIndex = new Dictionary<ScriptableState, int>();
                for (int i = 0; i < layers[l - 1].Count; i++) prevIndex[layers[l - 1][i]] = i;

                layers[l] = layers[l]
                    .OrderBy(s =>
                    {
                        var preds = predecessors[s].Where(prevIndex.ContainsKey).Select(p => (float)prevIndex[p]).ToList();
                        return preds.Count > 0 ? preds.Average() : float.MaxValue;
                    })
                    .ThenBy(s => s.name)
                    .ToList();
            }

            // 4) 定位：層 = X 欄。長鏈「換行」成多列（維持約 2:1 版面，方便截圖/總覽），
            //    奇偶欄交錯上下錯位，讓長距離回邊從節點之間穿過而不是蓋在節點上。
            const int wrapThreshold = 8;               // 超過這個層數就換行
            const float staggerY = 40f;                // 奇偶欄交錯量
            const float rowGap = 80f;                  // 列與列之間的額外間距

            int totalLayers = maxLayer + 1;
            int rowCount = Mathf.Max(1, Mathf.CeilToInt(totalLayers / (float)wrapThreshold));
            int colsPerRow = Mathf.CeilToInt(totalLayers / (float)rowCount);

            var result = new Dictionary<ScriptableState, Rect>();
            float rowBaseY = margin;
            for (int r = 0; r < rowCount; r++)
            {
                int first = r * colsPerRow;
                int last = Mathf.Min(first + colsPerRow - 1, maxLayer);
                int tallest = 1;
                for (int l = first; l <= last; l++) tallest = Mathf.Max(tallest, layers[l].Count);
                float rowHeight = tallest * spacingY + staggerY;

                for (int l = first; l <= last; l++)
                {
                    int col = l - first;
                    float x = margin + col * spacingX;
                    float layerBlock = layers[l].Count * spacingY;
                    float yOffset = (rowHeight - layerBlock) * 0.5f + (col % 2 == 1 ? staggerY : 0f);
                    for (int i = 0; i < layers[l].Count; i++)
                    {
                        result[layers[l][i]] = new Rect(
                            x, rowBaseY + yOffset + i * spacingY,
                            nodeWidth, nodeHeight);
                    }
                }
                rowBaseY += rowHeight + rowGap;
            }
            return result;
        }
        
        private void ClearGraph()
        {
            // 清除所有元素
            foreach (var element in graphElements.ToList())
            {
                RemoveElement(element);
            }
            stateNodes.Clear();
            edgeToTransition.Clear();
        }
        
        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            var compatiblePorts = new List<Port>();
            foreach (var port in ports.ToList())
            {
                if (startPort.node == port.node || startPort.direction == port.direction)
                    continue;
                    
                compatiblePorts.Add(port);
            }
            return compatiblePorts;
        }
        
        private struct TransitionInfo
        {
            public ScriptableState OriginState;
            public ScriptableState TrueState;
            public ScriptableState FalseState;
            public ScriptableCondition[] Conditions;
            public bool IsTrueTransition; // True 或 False 連線
        }
        
        // 存儲 Edge 到 TransitionInfo 的映射
        private Dictionary<Edge, TransitionInfo> edgeToTransition = new Dictionary<Edge, TransitionInfo>();
    }
    
    /// <summary>
    /// State 節點
    /// </summary>
    public class StateNode : Node
    {
        public ScriptableState State { get; private set; }
        public Port InputPort { get; private set; }
        public Port OutputPort { get; private set; }
        
        public StateNode(ScriptableState state, int index, bool isInitial)
        {
            State = state;
            title = isInitial ? $"⭐ {state.name}" : state.name;
            
            // 設置節點樣式（優化視覺設計，不使用白色背景）
            if (isInitial)
            {
                // 初始狀態使用深綠色背景
                style.backgroundColor = new Color(0.25f, 0.45f, 0.25f);
                style.borderTopWidth = 2;
                style.borderTopColor = new Color(0.4f, 0.8f, 0.4f);
            }
            else
            {
                // 普通狀態使用深灰色背景
                style.backgroundColor = new Color(0.3f, 0.3f, 0.35f);
            }
            
            // 設置節點邊框
            style.borderLeftWidth = 1;
            style.borderRightWidth = 1;
            style.borderTopWidth = 1;
            style.borderBottomWidth = 1;
            style.borderLeftColor = new Color(0.5f, 0.5f, 0.5f);
            style.borderRightColor = new Color(0.5f, 0.5f, 0.5f);
            style.borderTopColor = isInitial ? new Color(0.4f, 0.8f, 0.4f) : new Color(0.5f, 0.5f, 0.5f);
            style.borderBottomColor = new Color(0.5f, 0.5f, 0.5f);
            
            // 設置標題可點擊（連接到 SO）- 在節點創建完成後設置
            this.schedule.Execute(() =>
            {
                if (titleContainer != null && state != null)
                {
                    // 設置標題點擊事件
                    // 雙擊標題才 ping 資產；單擊不攔截（單擊+拖曳＝GraphView 的節點拖動，
                    // 之前在 MouseDown 就 StopPropagation 會吃掉拖曳起手，導致節點完全不能拖）
                    titleContainer.RegisterCallback<MouseDownEvent>(evt =>
                    {
                        if (evt.button == 0 && evt.clickCount == 2)
                        {
                            Selection.activeObject = state;
                            EditorUtility.FocusProjectWindow();
                            EditorGUIUtility.PingObject(state);
                            evt.StopPropagation();
                        }
                    });
                    
                    // 設置標題樣式（顯示為可點擊的鏈接）
                    titleContainer.RegisterCallback<MouseEnterEvent>(evt =>
                    {
                        titleContainer.style.opacity = 0.8f;
                    });
                    titleContainer.RegisterCallback<MouseLeaveEvent>(evt =>
                    {
                        titleContainer.style.opacity = 1f;
                    });
                }
            }).ExecuteLater(50);
            
            // 添加輸入端口
            InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
            InputPort.portName = "In";
            if (inputContainer != null)
            {
                inputContainer.Add(InputPort);
            }
            
            // 添加輸出端口
            OutputPort = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Multi, typeof(bool));
            OutputPort.portName = "Out";
            if (outputContainer != null)
            {
                outputContainer.Add(OutputPort);
            }
            
            // 添加節點內容（優化視覺設計）
            var infoContainer = new VisualElement();
            infoContainer.style.marginTop = 8;
            infoContainer.style.marginBottom = 8;
            infoContainer.style.marginLeft = 4;
            infoContainer.style.marginRight = 4;
            
            // State 索引標籤（小字體，淺灰色，適配深色背景）
            var indexLabel = new Label($"#{index}");
            indexLabel.style.fontSize = 9;
            indexLabel.style.color = new Color(0.7f, 0.7f, 0.7f);
            indexLabel.style.unityFontStyleAndWeight = FontStyle.Normal;
            indexLabel.style.marginBottom = 4;
            infoContainer.Add(indexLabel);
            
            // 分隔線（適配深色背景）
            var divider = new VisualElement();
            divider.style.height = 1;
            divider.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f);
            divider.style.marginTop = 4;
            divider.style.marginBottom = 6;
            infoContainer.Add(divider);
            
            // 顯示 SO 基本資訊（Actions 數量）
            AddBasicSOInfo(infoContainer, state);
            
            mainContainer.Add(infoContainer);
            
            // 點擊節點時同步選中 SO（顯示於 Unity Inspector）。
            // 千萬不要在這裡 StopPropagation —— SelectionDragger 靠同一個 MouseDown 起手，
            // 攔掉它＝整個節點無法拖曳（歷史 bug）。
            RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.button == 0)
                {
                    Selection.activeObject = state;
                }
            });
            
            RefreshExpandedState();
            RefreshPorts();
        }
        
        /// <summary>
        /// 添加 SO 基本資訊（優化視覺設計）
        /// </summary>
        private void AddBasicSOInfo(VisualElement container, ScriptableState state)
        {
            if (state == null) return;
            
            var serializedObject = new SerializedObject(state);
            
            // Entry Actions
            var entryActionsProp = serializedObject.FindProperty("entryActions");
            int entryCount = entryActionsProp != null && entryActionsProp.isArray ? entryActionsProp.arraySize : 0;
            
            // Exit Actions
            var exitActionsProp = serializedObject.FindProperty("exitActions");
            int exitCount = exitActionsProp != null && exitActionsProp.isArray ? exitActionsProp.arraySize : 0;
            
            // Update Actions
            var updateActionsProp = serializedObject.FindProperty("updateActions");
            int updateCount = updateActionsProp != null && updateActionsProp.isArray ? updateActionsProp.arraySize : 0;
            
            // Actions 資訊容器（使用網格布局）
            var actionsContainer = new VisualElement();
            actionsContainer.style.flexDirection = FlexDirection.Column;
            actionsContainer.style.marginTop = 4;
            actionsContainer.style.marginBottom = 6;
            
            // Entry Actions（綠色）
            if (entryCount > 0)
            {
                var entryRow = CreateActionRow("Entry", entryCount, new Color(0.2f, 0.7f, 0.2f));
                actionsContainer.Add(entryRow);
            }
            
            // Exit Actions（紅色）
            if (exitCount > 0)
            {
                var exitRow = CreateActionRow("Exit", exitCount, new Color(0.7f, 0.2f, 0.2f));
                actionsContainer.Add(exitRow);
            }
            
            // Update Actions（藍色）
            if (updateCount > 0)
            {
                var updateRow = CreateActionRow("Update", updateCount, new Color(0.2f, 0.4f, 0.7f));
                actionsContainer.Add(updateRow);
            }
            
            // 如果沒有 Actions，顯示提示（適配深色背景）
            if (entryCount == 0 && exitCount == 0 && updateCount == 0)
            {
                var emptyLabel = new Label("無 Actions");
                emptyLabel.style.fontSize = 9;
                emptyLabel.style.color = new Color(0.6f, 0.6f, 0.6f);
                emptyLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
                actionsContainer.Add(emptyLabel);
            }
            
            container.Add(actionsContainer);
        }
        
        /// <summary>
        /// 創建 Action 行（優化視覺）
        /// </summary>
        private VisualElement CreateActionRow(string label, int count, Color color)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 2;
            row.style.alignItems = Align.Center;
            
            // 顏色指示器
            var indicator = new VisualElement();
            indicator.style.width = 4;
            indicator.style.height = 12;
            indicator.style.backgroundColor = color;
            indicator.style.marginRight = 6;
            row.Add(indicator);
            
            // 標籤和數量（適配深色背景）
            var labelText = new Label($"{label}: {count}");
            labelText.style.fontSize = 9;
            labelText.style.color = new Color(0.85f, 0.85f, 0.85f);
            labelText.style.flexGrow = 1;
            row.Add(labelText);
            
            return row;
        }
        
    }
}
#endif
