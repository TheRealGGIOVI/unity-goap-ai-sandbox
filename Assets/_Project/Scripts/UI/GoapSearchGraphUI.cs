using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.GOAP;
using UnityEngine;

namespace GoapSandbox.UI
{
    /// <summary>
    /// Live A* Search Graph visualizer [H]: renders expanded SearchTraceNodes by depth,
    /// g/h/f costs, parent edges, and highlights the winning GOAP action chain.
    /// </summary>
    public sealed class GoapSearchGraphUI : MonoBehaviour
    {
        private sealed class NodeCardUI
        {
            public GameObject Root;
            public RectTransform Rect;
            public UnityEngine.UI.Image Bg;
            public UnityEngine.UI.Image Accent;
            public UnityEngine.UI.Text Label;
        }

        private const int MaxDisplayNodes = 12;
        private const float TextSupersample = 2f;

        private GameObject _root;
        private UnityEngine.UI.Text _headerText;
        private UnityEngine.UI.Text _metricsText;
        private RectTransform _graphCanvas;
        private readonly List<NodeCardUI> _nodePool = new List<NodeCardUI>(MaxDisplayNodes);
        private readonly List<UnityEngine.UI.Image> _edgePool = new List<UnityEngine.UI.Image>(MaxDisplayNodes);
        private readonly Dictionary<int, Vector2> _nodeCenters = new Dictionary<int, Vector2>(MaxDisplayNodes);

        private List<TacticalGoapAgent> _agents;
        private int _selectedIndex;
        private Font _font;
        private float _refreshTimer;

        private static readonly Color NeonCyan = new Color(0.05f, 0.90f, 1f, 1f);
        private static readonly Color NeonGreen = new Color(0.15f, 1f, 0.53f, 1f);
        private static readonly Color NeonAmber = new Color(1f, 0.68f, 0.12f, 1f);
        private static readonly Color TextLight = new Color(0.92f, 0.96f, 1f, 1f);

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform canvasTransform, Font font)
        {
            if (_root != null) return;
            _font = font;

            _root = new GameObject("GoapSearchGraphPanel");
            _root.transform.SetParent(canvasTransform, false);
            RectTransform rt = _root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-20f, 30f);
            rt.sizeDelta = new Vector2(640f, 420f);

            UnityEngine.UI.Image bg = _root.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.03f, 0.05f, 0.10f, 0.95f);

            _headerText = CreateCrispText("Header", _root.transform, new Vector2(16f, -12f), new Vector2(360f, 26f), 16, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
            _metricsText = CreateCrispText("Metrics", _root.transform, new Vector2(16f, -40f), new Vector2(608f, 24f), 13, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft);

            CreateSmallButton("PrevBtn", _root.transform, new Vector2(-190f, -10f), new Vector2(68f, 26f), "< PREV", () => CycleAgent(-1));
            CreateSmallButton("NextBtn", _root.transform, new Vector2(-114f, -10f), new Vector2(68f, 26f), "NEXT >", () => CycleAgent(1));
            CreateSmallButton("CloseBtn", _root.transform, new Vector2(-14f, -10f), new Vector2(88f, 26f), "CLOSE [H]", () => SetOpen(false));

            GameObject canvasArea = new GameObject("GraphCanvas");
            canvasArea.transform.SetParent(_root.transform, false);
            _graphCanvas = canvasArea.AddComponent<RectTransform>();
            _graphCanvas.anchorMin = new Vector2(0.5f, 0f);
            _graphCanvas.anchorMax = new Vector2(0.5f, 0f);
            _graphCanvas.pivot = new Vector2(0.5f, 0f);
            _graphCanvas.anchoredPosition = new Vector2(0f, 14f);
            _graphCanvas.sizeDelta = new Vector2(612f, 336f);
            UnityEngine.UI.Image areaBg = canvasArea.AddComponent<UnityEngine.UI.Image>();
            areaBg.color = new Color(0.05f, 0.08f, 0.14f, 0.92f);
            areaBg.raycastTarget = false;

            for (int i = 0; i < MaxDisplayNodes; i++)
            {
                GameObject edgeObj = new GameObject("Edge_" + i);
                edgeObj.transform.SetParent(_graphCanvas, false);
                RectTransform ert = edgeObj.AddComponent<RectTransform>();
                ert.anchorMin = new Vector2(0f, 1f);
                ert.anchorMax = new Vector2(0f, 1f);
                ert.pivot = new Vector2(0f, 0.5f);
                UnityEngine.UI.Image eImg = edgeObj.AddComponent<UnityEngine.UI.Image>();
                eImg.raycastTarget = false;
                edgeObj.SetActive(false);
                _edgePool.Add(eImg);
            }

            for (int i = 0; i < MaxDisplayNodes; i++)
            {
                GameObject card = new GameObject("TraceNode_" + i);
                card.transform.SetParent(_graphCanvas, false);
                RectTransform crt = card.AddComponent<RectTransform>();
                crt.anchorMin = new Vector2(0f, 1f);
                crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.sizeDelta = new Vector2(138f, 58f);
                UnityEngine.UI.Image cBg = card.AddComponent<UnityEngine.UI.Image>();
                cBg.raycastTarget = false;

                GameObject acc = new GameObject("Accent");
                acc.transform.SetParent(card.transform, false);
                RectTransform art = acc.AddComponent<RectTransform>();
                art.anchorMin = new Vector2(0f, 1f);
                art.anchorMax = new Vector2(1f, 1f);
                art.pivot = new Vector2(0.5f, 1f);
                art.sizeDelta = new Vector2(0f, 3f);
                UnityEngine.UI.Image aImg = acc.AddComponent<UnityEngine.UI.Image>();
                aImg.raycastTarget = false;

                UnityEngine.UI.Text lbl = CreateCrispText("Lbl", card.transform, new Vector2(6f, -6f), new Vector2(126f, 48f), 11, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter);
                card.SetActive(false);
                _nodePool.Add(new NodeCardUI { Root = card, Rect = crt, Bg = cBg, Accent = aImg, Label = lbl });
            }

            _root.SetActive(false);
        }

        public void SetAgents(List<TacticalGoapAgent> agents)
        {
            _agents = agents;
            if (_selectedIndex >= (agents != null ? agents.Count : 0)) _selectedIndex = 0;
            RefreshGraph();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (_root == null) return;
            _root.SetActive(open);
            if (open) RefreshGraph();
        }

        private void CycleAgent(int delta)
        {
            if (_agents == null || _agents.Count == 0) return;
            _selectedIndex = (_selectedIndex + delta + _agents.Count) % _agents.Count;
            RefreshGraph();
        }

        private void Update()
        {
            if (!IsOpen) return;
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.18f;
                RefreshGraph();
            }
        }

        private void RefreshGraph()
        {
            if (_root == null || !_root.activeSelf) return;

            for (int i = 0; i < _nodePool.Count; i++) _nodePool[i].Root.SetActive(false);
            for (int i = 0; i < _edgePool.Count; i++) _edgePool[i].gameObject.SetActive(false);

            if (_agents == null || _agents.Count == 0)
            {
                _headerText.text = "A* GOAP SEARCH TREE  //  NO UNITS";
                _metricsText.text = "Waiting for agents...";
                return;
            }

            if (_selectedIndex < 0 || _selectedIndex >= _agents.Count) _selectedIndex = 0;
            TacticalGoapAgent agent = _agents[_selectedIndex];
            if (agent == null) return;

            PlanResult plan = agent.LastPlan;
            string goalName = (plan != null && plan.Goal != null) ? plan.Goal.Name : "Idle";
            _headerText.text = string.Format("A* SEARCH TREE  //  {0} ({1}/{2})", agent.AgentId, _selectedIndex + 1, _agents.Count);

            if (plan == null || plan.SearchTrace == null || plan.SearchTrace.Count == 0)
            {
                _metricsText.text = string.Format("Goal: {0}  |  No active search trace yet (press REPLAN).", goalName);
                return;
            }

            _metricsText.text = string.Format("Goal: {0}  |  Total Cost: {1:0.0}  |  Expanded: {2} nodes  |  Time: {3:0.0000} ms",
                goalName, plan.TotalCost, plan.NodesExpanded, plan.ElapsedMilliseconds);

            IReadOnlyList<SearchTraceNode> trace = plan.SearchTrace;
            int count = Mathf.Min(trace.Count, MaxDisplayNodes);

            var byDepth = new Dictionary<int, List<SearchTraceNode>>();
            int maxDepth = 0;
            for (int i = 0; i < count; i++)
            {
                SearchTraceNode n = trace[i];
                int d = Mathf.Clamp(n.Depth, 0, 3);
                if (d > maxDepth) maxDepth = d;
                if (!byDepth.TryGetValue(d, out List<SearchTraceNode> list))
                {
                    list = new List<SearchTraceNode>();
                    byDepth[d] = list;
                }
                list.Add(n);
            }

            _nodeCenters.Clear();
            float colStep = maxDepth > 0 ? 450f / maxDepth : 0f;
            int poolIdx = 0;

            foreach (var kvp in byDepth)
            {
                int d = kvp.Key;
                List<SearchTraceNode> colNodes = kvp.Value;
                float x = 78f + d * colStep;
                float spacing = 310f / Mathf.Max(1, colNodes.Count + 1);

                for (int r = 0; r < colNodes.Count && poolIdx < MaxDisplayNodes; r++)
                {
                    SearchTraceNode n = colNodes[r];
                    float y = -(spacing * (r + 1));

                    NodeCardUI ui = _nodePool[poolIdx++];
                    ui.Root.SetActive(true);
                    ui.Rect.anchoredPosition = new Vector2(x, y);

                    Color accent = n.IsOnWinningPath ? NeonGreen : NeonAmber;
                    ui.Bg.color = n.IsOnWinningPath
                        ? new Color(0.06f, 0.24f, 0.16f, 0.96f)
                        : new Color(0.10f, 0.13f, 0.20f, 0.90f);
                    ui.Accent.color = accent;
                    ui.Label.color = n.IsOnWinningPath ? Color.white : new Color(0.76f, 0.84f, 0.92f, 1f);
                    ui.Label.text = string.Format("{0}\ng={1:0.0}  h={2:0.0}  f={3:0.0}", n.ActionName, n.G, n.H, n.F);

                    _nodeCenters[n.Id] = new Vector2(x, y);
                }
            }

            int edgeIdx = 0;
            for (int i = 0; i < count && edgeIdx < _edgePool.Count; i++)
            {
                SearchTraceNode n = trace[i];
                if (n.ParentId < 0) continue;
                if (!_nodeCenters.TryGetValue(n.ParentId, out Vector2 from) ||
                    !_nodeCenters.TryGetValue(n.Id, out Vector2 to)) continue;

                UnityEngine.UI.Image edge = _edgePool[edgeIdx++];
                edge.gameObject.SetActive(true);
                RectTransform ert = edge.rectTransform;
                Vector2 delta = to - from;
                ert.anchoredPosition = from;
                ert.sizeDelta = new Vector2(delta.magnitude, n.IsOnWinningPath ? 3f : 1.5f);
                ert.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                edge.color = n.IsOnWinningPath ? NeonGreen : new Color(0.45f, 0.55f, 0.68f, 0.55f);
            }
        }

        private void CreateSmallButton(string name, Transform parent, Vector2 pos, Vector2 size, string label, UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            UnityEngine.UI.Image img = obj.AddComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.08f, 0.14f, 0.24f, 1f);
            UnityEngine.UI.Button btn = obj.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            CreateCrispText("Txt", obj.transform, new Vector2(2f, -2f), new Vector2(size.x - 4f, size.y - 4f), 11, FontStyle.Bold, NeonCyan, TextAnchor.MiddleCenter).text = label;
        }

        private UnityEngine.UI.Text CreateCrispText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size * TextSupersample;
            rt.localScale = new Vector3(1f / TextSupersample, 1f / TextSupersample, 1f);
            UnityEngine.UI.Text text = obj.AddComponent<UnityEngine.UI.Text>();
            text.font = _font;
            text.fontSize = Mathf.Clamp(Mathf.RoundToInt(fontSize * TextSupersample), 16, 120);
            text.fontStyle = style;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }
    }
}
