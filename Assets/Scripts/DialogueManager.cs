using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;


public class DialogueManager : MonoBehaviour
{
    private Queue<string> storyQueue = new Queue<string>();
    private string currentStoryId;
    private bool allStoriesFinished = false;
    public static DialogueManager Instance;


    [Serializable]
    public class StoryUIConfig
    {
        public string storyId; // 故事ID（需与分数管理的storyId一致）
        public GameObject dialogueUIPrefab; // 该故事的UI预制体
        public TMP_FontAsset storyFont; // 该故事的专属字体（可选）
    }

    [Serializable]
    public class DialogueTreeData
    {
        public string title; // 故事名称
        public string startNodeId; // 起始节点ID
        public List<DialogueNode> nodes = new List<DialogueNode>(); // 所有对话节点

        // 根据ID查找节点
        public DialogueNode GetNodeById(string nodeId)
        {
            return nodes.Find(n => n.nodeId == nodeId);
        }
    }

    [Serializable]
    public class DialogueNode
    {
        public string nodeId; // 节点ID（如"C5_001"）
        public string dialogueText; // 对话文本
        public float posX; // 编辑器用坐标（可不填）
        public float posY; // 编辑器用坐标（可不填）
        public string imageResPath; // 图片资源路径
        public List<DialogueOption> options = new List<DialogueOption>(); // 选项列表
    }

    [Serializable]
    public class DialogueOption
    {
        public string id; // 选项ID（如"C5_001_opt01"）
        public string text; // 选项文本
        public string nextNodeId; // 跳转节点ID
        public List<ScoreEffect> scoreEffects = new List<ScoreEffect>(); // 分数效果
        public AudioTriggerType audioTriggerType; // 音频触发类型
        public string audioResPath; // 音频资源路径
        public bool isLoop; // 是否循环（BGM用）
        public float audioVolume = 1f; // 音量
    }

    public enum AudioTriggerType
    {
        None,          // 不触发
        PlayBGM,       // 播放BGM
        PlaySoundEffect // 播放音效
    }

    [Header("显示节奏设置")]
    public float delta1 = 0.6f;               // 图片显示后多少秒开始文字淡入
    public float delta2 = 1.0f;               // 文字显示后多少秒开始选项淡入

    [Header("淡入淡出时长")]
    public float fadeDurationImage = 0.5f;    // 图片淡入时长
    public float fadeDurationText = 0.4f;     // 文字淡入时长
    public float fadeDurationOptions = 0.4f;  // 选项淡入时长
    public float fadeOutDuration = 0.4f;      // 退出时三者同时淡出时长

    [Header("全局默认配置")]
    public TMP_FontAsset defaultFont; // 默认字体
    public GameObject defaultButtonPrefab; // 默认选项按钮预制体

    [Header("故事UI配置")]
    public List<StoryUIConfig> allStoryUIConfigs = new List<StoryUIConfig>(); // 所有故事的UI配置

    // 当前状态变量
    private DialogueTreeData currentDialogueData; // 当前对话数据
    private TMP_Text currentDialogueText; // 当前对话文本框
    private Transform currentButtonParent; // 当前按钮父容器
    private Image currentNodeImage; // 当前节点图片
    private GameObject currentDialogueUI; // 当前显示的UI实例
    private ScoreManager scoreManager; // 分数管理器引用

    void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            scoreManager = FindObjectOfType<ScoreManager>();
            if (scoreManager == null)
            {
                Debug.LogError("[DialogueManager] 未找到ScoreManager，请在场景中添加");
            }

            InitRandomStoryQueue();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        scoreManager.startTime = DateTime.Now;
        // ✅ 在游戏启动后自动开始第一个随机故事
        if (storyQueue.Count > 0)
        {
            currentStoryId = storyQueue.Dequeue();
            Debug.Log($"[DialogueManager] 启动第一个随机故事：{currentStoryId}");
            LoadAndSwitchStory(currentStoryId, $"DialogueConfigs/{currentStoryId}", $"DialogueConfigs/scoreTypes");
        }
        else
        {
            Debug.LogError("[DialogueManager] storyQueue为空，未能启动任何故事！");
        }
    }

    private void InitRandomStoryQueue()
    {
        List<string> allStories = new List<string>{"C1", "C2", "C3", "C4", "C5", "C6", "L1", "L2", "L3", "L4"};

        System.Random random = new System.Random();
        int n = allStories.Count;
        while(n > 1)
        {
            n--;
            int l = random.Next(n + 1);
            (allStories[n], allStories[l]) = (allStories[l], allStories[n]);
        }

        foreach(string storyId in allStories)
        {
            storyQueue.Enqueue(storyId);
        }

        Debug.Log($"[DialogueManager] 随机故事顺序初始化完成：{string.Join(",", allStories)}");

    }
    // 【对外接口】加载并切换到指定故事
    public void LoadAndSwitchStory(string storyId, string dialogueResPath, string scoreTypesResPath)
    {
        // 1. 加载故事UI
        bool uiLoaded = LoadStoryUI(storyId);
        if (!uiLoaded) return;

        // 2. 加载分数类型

        // 3. 加载对话数据
        LoadDialogueData(dialogueResPath);

        // 4. 启动对话
        StartDialogue();
    }

    public void LoadNextStory()
    {
        if (storyQueue.Count == 0)
        {
            allStoriesFinished = true;
            ShowExitButton();
            Debug.Log("[DialogueManager] 所有故事已完成！");
            return;
        }

        currentStoryId = storyQueue.Dequeue();
        Debug.Log($"[DialogueManager] 加载下一个故事：{currentStoryId}");

        LoadAndSwitchStory(currentStoryId, $"DialogueConfigs/{currentStoryId}", $"DialogueConfigs/scoreTypes");
    }

    // 加载故事专属UI
    private bool LoadStoryUI(string storyId)
    {
        // 查找UI配置
        StoryUIConfig config = allStoryUIConfigs.Find(c => c.storyId == storyId);
        if (config == null)
        {
            Debug.LogError($"[DialogueManager] 未找到故事{storyId}的UI配置");
            return false;
        }
        if (config.dialogueUIPrefab == null)
        {
            Debug.LogError($"[DialogueManager] 故事{storyId}的UI预制体未赋值");
            return false;
        }

        // 销毁旧UI
        DestroyOldUI();

        // 实例化新UI
        currentDialogueUI = Instantiate(config.dialogueUIPrefab, transform, false);
        DontDestroyOnLoad(currentDialogueUI);

        // 查找核心组件
        currentDialogueText = currentDialogueUI.transform.Find("DialogueText")?.GetComponent<TMP_Text>();
        currentButtonParent = currentDialogueUI.transform.Find("ButtonParent");
        currentNodeImage = currentDialogueUI.transform.Find("NodeImage")?.GetComponent<Image>();

        // 验证组件
        if (currentNodeImage == null)
        {
            Debug.LogWarning($"[DialogueManager] 故事{storyId}的UI中未找到NodeImage组件（可选）");
        }
        if (currentDialogueText == null)
        {
            Debug.LogError($"[DialogueManager] 故事{storyId}的UI中未找到DialogueText（TMP_Text）");
            return false;
        }
        if (currentButtonParent == null)
        {
            Debug.LogError($"[DialogueManager] 故事{storyId}的UI中未找到ButtonParent");
            return false;
        }

        // 设置字体
        currentDialogueText.font = config.storyFont ?? defaultFont;
        Debug.Log($"[DialogueManager] 故事{storyId}的UI加载成功");
        return true;
    }

    // 销毁旧UI
    private void DestroyOldUI()
    {
        if (currentDialogueUI != null)
        {
            Destroy(currentDialogueUI);
        }
        currentDialogueText = null;
        currentButtonParent = null;
        currentDialogueUI = null;
    }

    // 加载对话数据（从Resources）
    private void LoadDialogueData(string resourcesPath)
    {
        TextAsset jsonAsset = Resources.Load<TextAsset>(resourcesPath);
        if (jsonAsset == null)
        {
            Debug.LogError($"[DialogueManager] 未找到对话数据：Resources/{resourcesPath}.json");
            currentDialogueData = null;
            return;
        }

        try
        {
            currentDialogueData = JsonUtility.FromJson<DialogueTreeData>(jsonAsset.text);
            Debug.Log($"[DialogueManager] 加载对话数据成功：{currentDialogueData.title}，共{currentDialogueData.nodes.Count}个节点");
        }
        catch (Exception e)
        {
            Debug.LogError($"[DialogueManager] 解析对话数据失败：{e.Message}");
            currentDialogueData = null;
        }
    }

    // 启动对话（显示起始节点）
    private void StartDialogue()
    {
        if (currentDialogueData == null || currentDialogueText == null || currentButtonParent == null)
        {
            Debug.LogError("[DialogueManager] 对话数据或UI未准备好，无法启动");
            return;
        }

        string startNodeId = currentDialogueData.startNodeId;
        if (string.IsNullOrEmpty(startNodeId) && currentDialogueData.nodes.Count > 0)
        {
            startNodeId = currentDialogueData.nodes[0].nodeId; //  fallback：用第一个节点
        }

        if (!string.IsNullOrEmpty(startNodeId))
        {
            // ✅ 清空旧的按钮和图片
            ClearOptions();

            OpenNode(startNodeId);
        }
        else
        {
            Debug.LogError("[DialogueManager] 未找到起始节点");
        }
    }

    // 打开指定节点（显示文本+生成选项）
    // public void OpenNode(string nodeId)
    // {
    //     // 清空旧选项
    //     ClearOptions();

    //     // 查找节点
    //     DialogueNode node = currentDialogueData?.GetNodeById(nodeId);
    //     if (node == null)
    //     {
    //         currentDialogueText.text = "错误：未找到节点";
    //         return;
    //     }

    //     // 显示对话文本：删除强制设置默认字体的代码，保留原有的故事专属字体
    //     currentDialogueText.text = node.dialogueText;
    //     // 修改 ForceMeshUpdate 参数为 false：同步更新布局和渲染（关键修复）
    //     currentDialogueText.ForceMeshUpdate(false);

    //     // === 显示节点图片 ===
    //     if (currentNodeImage != null)
    //     {
    //         if (!string.IsNullOrEmpty(node.imageResPath))
    //         {
    //             // 从 Resources 加载 Sprite
    //             Sprite nodeSprite = Resources.Load<Sprite>(node.imageResPath);
    //             if (nodeSprite != null)
    //             {
    //                 currentNodeImage.sprite = nodeSprite;
    //                 currentNodeImage.enabled = true;
    //             }
    //             else
    //             {
    //                 Debug.LogWarning($"[DialogueManager] 未找到图片资源：{node.imageResPath}");
    //                 currentNodeImage.enabled = false;
    //             }
    //         }
    //         else
    //         {
    //             // 如果节点没定义图片，可选择是否清空
    //             currentNodeImage.enabled = false; // 或保留上一个图像，看需求
    //         }
    //     }

    //     if(node.options == null || node.options.Count == 0)
    //     {
            
    //         if (storyQueue.Count > 0 && !allStoriesFinished)
    //         {
    //             ShowNextStoryButton(); // 还有下一个故事
    //         }
    //         else
    //         {
    //             ShowExitButton(); // 最后一个故事
    //         }
    //         return;
    //     }
    //     else
    //     {
    //         // 生成选项按钮
    //         foreach (var option in node.options)
    //         {
    //             if (defaultButtonPrefab == null)
    //             {
    //                 Debug.LogError("[DialogueManager] 未设置默认按钮预制体");
    //                 break;
    //             }

    //             // 实例化按钮
    //             GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
    //             Button btn = btnObj.GetComponent<Button>();
    //             TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();

    //             // 设置按钮文本
    //             if (btnText != null)
    //             {
    //                 SetTextFont(btnText, defaultFont);
    //                 btnText.text = option.text; // 不强制更新布局和渲染
    //                 btnText.ForceMeshUpdate(false);
    //             }

    //             // 绑定点击事件
    //             if (btn != null)
    //             {
    //                 DialogueOption capturedOption = option; // 闭包捕获当前选项
    //                 btn.onClick.AddListener(() => OnOptionSelected(capturedOption));
    //             }
    //         }
    //     }
    // }
    // public void OpenNode(string nodeId)
    // {
    //     StopAllCoroutines(); // 停止上一个节点的展示协程
    //     StartCoroutine(OpenNodeCoroutine(nodeId));
    // }

    private IEnumerator OpenNodeCoroutine(string nodeId)
    {
        ClearOptions();

        DialogueNode node = currentDialogueData?.GetNodeById(nodeId);
        if (node == null)
        {
            currentDialogueText.text = "错误：未找到节点";
            yield break;
        }

        // === Step 1: 显示节点图片 ===
        if (currentNodeImage != null)
        {
            if (!string.IsNullOrEmpty(node.imageResPath))
            {
                Sprite nodeSprite = Resources.Load<Sprite>(node.imageResPath);
                if (nodeSprite != null)
                {
                    currentNodeImage.sprite = nodeSprite;
                    currentNodeImage.enabled = true;
                }
                else
                {
                    Debug.LogWarning($"[DialogueManager] 未找到图片资源：{node.imageResPath}");
                    currentNodeImage.enabled = false;
                }
            }
            else
            {
                currentNodeImage.enabled = false;
            }
        }

        // 图片显示后等待 delta1 秒
        yield return new WaitForSeconds(delta1);

        // === Step 2: 显示文本 ===
        currentDialogueText.text = node.dialogueText;
        currentDialogueText.ForceMeshUpdate(false);

        // 文本显示后等待 delta2 秒
        yield return new WaitForSeconds(delta2);

        // === Step 3: 显示选项 ===
        if (node.options == null || node.options.Count == 0)
        {
            if (storyQueue.Count > 0 && !allStoriesFinished)
            {
                ShowNextStoryButton();
            }
            else
            {
                ShowExitButton();
            }
            yield break;
        }

        foreach (var option in node.options)
        {
            if (defaultButtonPrefab == null)
            {
                Debug.LogError("[DialogueManager] 未设置默认按钮预制体");
                yield break;
            }

            GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
            Button btn = btnObj.GetComponent<Button>();
            TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();

            if (btnText != null)
            {
                SetTextFont(btnText, defaultFont);
                btnText.text = option.text;
                btnText.ForceMeshUpdate(false);
            }

            if (btn != null)
            {
                DialogueOption capturedOption = option;
                btn.onClick.AddListener(() => OnOptionSelected(capturedOption));
            }
        }
    }


    private void SetTextFont(TMP_Text tmpText, TMP_FontAsset fallbackFont)
    {
        if (tmpText == null) return;
        // 核心：如果文本已有字体（比如故事专属字体），就不覆盖；只有为空时才用默认字体
        if (tmpText.font == null && fallbackFont != null)
        {
            tmpText.font = fallbackFont;
            Debug.Log($"[字体设置] 文本使用默认字体：{fallbackFont.name}");
        }
    }

    // 选项被选择时的逻辑
    // private void OnOptionSelected(DialogueOption option)
    // {
    //     // 应用分数效果
    //     scoreManager?.ApplyEffects(option.scoreEffects);
        

    //     // 触发音频
    //     TriggerAudio(option);

    //     // 跳转节点或结束
    //     if (!string.IsNullOrEmpty(option.nextNodeId))
    //     {
    //         // ✅ 清空旧文本，避免停留几秒的旧内容
    //     currentDialogueText.text = "";
    //     if (currentNodeImage != null)
    //         currentNodeImage.enabled = false;
    //         // ===== 新增：跨故事跳转支持 =====
    //         if (option.nextNodeId.StartsWith("GOTO:"))
    //         {
    //             string nextStoryId = option.nextNodeId.Replace("GOTO:", "");

    //             // 这里你需要准备 C6 的资源路径（对话JSON + 分数JSON）
    //             LoadAndSwitchStory(nextStoryId, $"DialogueConfigs/{nextStoryId}", $"DialogueConfigs/scoreTypes");
    //             return;
    //         }
    //         // =================================

    //         StartCoroutine(SwitchNodeSmooth(option.nextNodeId));
    //     }
    //     else{
    //         currentDialogueText.text = "对话结束";
    //         ClearOptions();
    //     }
    // }

    // Replace OpenNode(...) with this:
    private void OnOptionSelected(DialogueOption option)
{
    // 应用分数效果
    scoreManager?.ApplyEffects(option.scoreEffects);

    // 触发音频
    TriggerAudio(option);

    // 现在统一做淡出并切换　（传入 nextNodeId，GOTO 特判）
    string nextId = option.nextNodeId;
    StartCoroutine(FadeOutAllAndSwitch(nextId, false));
}

public void OpenNode(string nodeId)
{
    // Stop any previous sequence to avoid冲突
    StopAllCoroutines();

    // start the sequence coroutine which will handle image->text->options fade in
    StartCoroutine(OpenNodeSequence(nodeId));
}

private IEnumerator FadeOutAllAndSwitch(string nextNodeId, bool useNextStory)
{
    // 禁用所有按钮防止重复点击
    if (currentButtonParent != null)
    {
        foreach (Button b in currentButtonParent.GetComponentsInChildren<Button>())
            b.interactable = false;
    }

    // 获取/创建 CanvasGroups
    CanvasGroup imageGroup = currentNodeImage != null ? EnsureCanvasGroup(currentNodeImage.gameObject, out _) : null;
    CanvasGroup textGroup = EnsureCanvasGroup(currentDialogueText.gameObject, out _);
    CanvasGroup optionsGroup = currentButtonParent != null ? EnsureCanvasGroup(currentButtonParent.gameObject, out _) : null;

    // 同步淡出三者
    float timer = 0f;
    float startImageA = imageGroup != null ? imageGroup.alpha : 1f;
    float startTextA = textGroup != null ? textGroup.alpha : 1f;
    float startOptionsA = optionsGroup != null ? optionsGroup.alpha : 1f;

    while (timer < fadeOutDuration)
    {
        timer += Time.deltaTime;
        float t = timer / fadeOutDuration;
        if (imageGroup != null) imageGroup.alpha = Mathf.Lerp(startImageA, 0f, t);
        if (textGroup != null) textGroup.alpha = Mathf.Lerp(startTextA, 0f, t);
        if (optionsGroup != null) optionsGroup.alpha = Mathf.Lerp(startOptionsA, 0f, t);
        yield return null;
    }

    if (imageGroup != null) imageGroup.alpha = 0f;
    if (textGroup != null) textGroup.alpha = 0f;
    if (optionsGroup != null) optionsGroup.alpha = 0f;

    // 清空当前显示的东西
    currentDialogueText.text = "";
    ClearOptions();
    if (currentNodeImage != null) currentNodeImage.enabled = false;

    // 切换到下一个
    if (useNextStory)
    {
        // 用队列取下一个故事
        LoadNextStory();
    }
    else
    {
        if (!string.IsNullOrEmpty(nextNodeId))
        {
            // 跨故事 GOTO
            if (nextNodeId.StartsWith("GOTO:"))
            {
                string nextStoryId = nextNodeId.Replace("GOTO:", "");
                LoadAndSwitchStory(nextStoryId, $"DialogueConfigs/{nextStoryId}", $"DialogueConfigs/scoreTypes");
            }
            else
            {
                // 进入下一个 node（OpenNode 会做新节点的淡入序列）
                OpenNode(nextNodeId);
            }
        }
        else
        {
            // 没有 nextNodeId，判定为对话结束
            if (storyQueue.Count > 0)
            {
                // 如果还有故事，加载下一个故事
                LoadNextStory();
            }
            else
            {
                ShowExitButton();
            }
        }
    }
}

// 确保对象上有 CanvasGroup 并返回它；第二个 out 用不到可以忽略
private CanvasGroup EnsureCanvasGroup(GameObject go, out CanvasGroup outCg)
{
    if (go == null)
    {
        outCg = null;
        return null;
    }
    CanvasGroup cg = go.GetComponent<CanvasGroup>();
    if (cg == null) cg = go.AddComponent<CanvasGroup>();
    outCg = cg;
    return cg;
}

// 缓动 CanvasGroup alpha 的协程式封装
private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
{
    if (cg == null)
    {
        yield break;
    }
    float timer = 0f;
    cg.alpha = from;
    while (timer < duration)
    {
        timer += Time.deltaTime;
        cg.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(timer / duration));
        yield return null;
    }
    cg.alpha = to;
}

// 创建单个选项按钮（但不做淡入，父容器的 alpha 控制整体显隐）
private void CreateOptionButton(DialogueOption option)
{
    if (defaultButtonPrefab == null || currentButtonParent == null) return;

    GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
    Button btn = btnObj.GetComponent<Button>();
    TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();

    if (btnText != null)
    {
        SetTextFont(btnText, defaultFont);
        btnText.text = option.text;
        btnText.ForceMeshUpdate(false);
    }

    if (btn != null)
    {
        DialogueOption capturedOption = option;
        btn.onClick.AddListener(() => OnOptionSelected(capturedOption));
    }
}

private IEnumerator OpenNodeSequence(string nodeId)
{
    // 清空旧选项（但不销毁 CanvasGroup，因为我们需要复用它）
    ClearOptions();

    // 查找节点
    DialogueNode node = currentDialogueData?.GetNodeById(nodeId);
    if (node == null)
    {
        currentDialogueText.text = "错误：未找到节点";
        yield break;
    }

    // 确保 CanvasGroup 存在（图片、文字、按钮父容器）
    CanvasGroup imageGroup = null;
    CanvasGroup textGroup = EnsureCanvasGroup(currentDialogueText.gameObject, out textGroup);
    if (currentNodeImage != null)
    {
        imageGroup = EnsureCanvasGroup(currentNodeImage.gameObject, out _);
    }
    CanvasGroup optionsGroup = null;
    if (currentButtonParent != null)
    {
        optionsGroup = EnsureCanvasGroup(currentButtonParent.gameObject, out _);
    }

    // 初始状态：image 可见（如果存在 sprite 会后面淡入），text/options 隐藏
    // 先加载图片资源（但先把 alpha 置 0）
    if (imageGroup != null) imageGroup.alpha = 0f;
    if (textGroup != null) textGroup.alpha = 0f;
    if (optionsGroup != null) optionsGroup.alpha = 0f;

    // 图片处理
    if (currentNodeImage != null && !string.IsNullOrEmpty(node.imageResPath))
    {
        Sprite nodeSprite = Resources.Load<Sprite>(node.imageResPath);
        if (nodeSprite != null)
        {
            currentNodeImage.sprite = nodeSprite;
            currentNodeImage.enabled = true;
        }
        else
        {
            Debug.LogWarning($"[DialogueManager] 未找到图片资源：{node.imageResPath}");
            currentNodeImage.enabled = false;
        }
    }
    else
    {
        if (currentNodeImage != null) currentNodeImage.enabled = false;
    }

    // 图片淡入
    if (imageGroup != null)
        yield return FadeCanvasGroup(imageGroup, imageGroup.alpha, 1f, fadeDurationImage);
    else
        yield return null;

    // 等待 delta1 秒后（图片出现后），开始文字淡入
    yield return new WaitForSeconds(delta1);

    // 立即设置文本（但 alpha 仍为0，由淡入控制可见）
    currentDialogueText.text = node.dialogueText;
    currentDialogueText.ForceMeshUpdate(false);

    // 文字淡入
    if (textGroup != null)
        yield return FadeCanvasGroup(textGroup, textGroup.alpha, 1f, fadeDurationText);

    // 等待 delta2 秒后开始显示选项
    yield return new WaitForSeconds(delta2);

    // 生成选项（生成后 optionsGroup alpha = 0，淡入）
    if (node.options != null && node.options.Count > 0)
    {
        // ensure buttons are created but keep parent alpha at 0 (so they are invisible)
        foreach (var option in node.options)
        {
            CreateOptionButton(option);
        }

        // 再淡入 options 父容器（所有按钮会同时显现）
        if (optionsGroup != null)
            yield return FadeCanvasGroup(optionsGroup, optionsGroup.alpha, 1f, fadeDurationOptions);
    }
    else
    {
        // 没有选项：显示下一个或退出按钮（也需要创建按钮并淡入）
        if (storyQueue.Count > 0 && !allStoriesFinished)
        {
            // 创建“继续下一个故事”按钮并淡入
            GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
            Button btn = btnObj.GetComponent<Button>();
            TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();
            if (btnText != null)
            {
                btnText.text = "继续下一个故事";
                SetTextFont(btnText, defaultFont);
                btnText.ForceMeshUpdate(false);
            }
            if (btn != null) btn.onClick.AddListener(() =>
            {
                // start fade-out and load next story
                StartCoroutine(FadeOutAllAndSwitch(null, true));
            });

            // fade in optionsGroup if exists
            if (optionsGroup != null)
                yield return FadeCanvasGroup(optionsGroup, optionsGroup.alpha, 1f, fadeDurationOptions);
        }
        else
        {
            // 创建“退出对话”按钮
            GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
            Button btn = btnObj.GetComponent<Button>();
            TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();
            if (btnText != null)
            {
                btnText.text = "退出对话";
                SetTextFont(btnText, defaultFont);
                btnText.ForceMeshUpdate(false);
            }
            if (btn != null) btn.onClick.AddListener(OnExitButtonClicked);

            if (optionsGroup != null)
                yield return FadeCanvasGroup(optionsGroup, optionsGroup.alpha, 1f, fadeDurationOptions);
        }
    }

    yield break;
}



    private IEnumerator SwitchNodeSmooth(string nextNodeId)
    {
        // 获取当前对象透明度组件（文字 + 图片）
        CanvasGroup textGroup = currentDialogueText.GetComponent<CanvasGroup>();
        CanvasGroup imageGroup = currentNodeImage != null ? currentNodeImage.GetComponent<CanvasGroup>() : null;

        // 如果没挂 CanvasGroup，就动态添加一个
        if (textGroup == null) textGroup = currentDialogueText.gameObject.AddComponent<CanvasGroup>();
        if (imageGroup == null && currentNodeImage != null) imageGroup = currentNodeImage.gameObject.AddComponent<CanvasGroup>();

        // 1️⃣ 旧内容淡出
        float fadeOutDuration = 0.5f;
        float timer = 0f;
        while (timer < fadeOutDuration)
        {
            timer += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, timer / fadeOutDuration);
            textGroup.alpha = alpha;
            if (imageGroup != null) imageGroup.alpha = alpha;
            yield return null;
        }

        textGroup.alpha = 0f;
        if (imageGroup != null) imageGroup.alpha = 0f;

        // 清空旧文本
        currentDialogueText.text = "";
        if (currentNodeImage != null)
            currentNodeImage.enabled = false;

        // 2️⃣ 延迟（如想立即显示可设为 0）
        yield return new WaitForSeconds(0.2f);

        // 3️⃣ 切换新节点（这一步会触发新图片和文字加载）
        OpenNode(nextNodeId);

        // ✅ 等待新节点的文本生成（如果 OpenNode 里有延迟显示）
        yield return new WaitUntil(() => !string.IsNullOrEmpty(currentDialogueText.text));

        // 4️⃣ 新内容淡入
        float fadeInDuration = 0.5f;
        timer = 0f;
        while (timer < fadeInDuration)
        {
            timer += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, 1f, timer / fadeInDuration);
            textGroup.alpha = alpha;
            if (imageGroup != null) imageGroup.alpha = alpha;
            yield return null;
        }

        textGroup.alpha = 1f;
        if (imageGroup != null) imageGroup.alpha = 1f;
    }


    // 触发音频（调用AudioManager）
    private void TriggerAudio(DialogueOption option)
    {
        if (AudioManager.Instance == null) return;

        switch (option.audioTriggerType)
        {
            case AudioTriggerType.PlayBGM:
                AudioManager.Instance.PlayBGM(option.audioResPath, option.audioVolume, option.isLoop);
                break;
            case AudioTriggerType.PlaySoundEffect:
                AudioManager.Instance.PlaySoundEffect(option.audioResPath, option.audioVolume);
                break;
            case AudioTriggerType.None:
                // 不操作
                break;
        }
    }

    // 清空选项按钮
    private void ClearOptions()
    {
        if (currentButtonParent == null) return;
        for (int i = currentButtonParent.childCount - 1; i >= 0; i--)
        {
            Transform child = currentButtonParent.GetChild(i);
            DestroyImmediate(child.gameObject); // 立即销毁，释放TMP资源
        }
    }

    private void ShowExitButton()
    {
        if (currentButtonParent == null || defaultButtonPrefab == null) return;

        GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
        Button btn = btnObj.GetComponent<Button>();
        TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();

        if (btnText != null)
        {
            btnText.text = "退出对话";
            SetTextFont(btnText, defaultFont);
            btnText.ForceMeshUpdate(false);
        }

        if (btn != null) btn.onClick.AddListener(OnExitButtonClicked);
    }

    private void OnExitButtonClicked()
    {
        scoreManager.SaveScoresToJson();
        DestroyOldUI();
        Debug.Log("已退出对话，分数已保存");
    }

    private void ShowNextStoryButton()
    {
        if (currentButtonParent == null || defaultButtonPrefab == null) return;

        GameObject btnObj = Instantiate(defaultButtonPrefab, currentButtonParent);
        Button btn = btnObj.GetComponent<Button>();
        TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();

        if (btnText != null)
        {
            btnText.text = "继续下一个故事";
            SetTextFont(btnText, defaultFont);
            btnText.ForceMeshUpdate(false);
        }

        if (btn != null)
        {
            btn.onClick.AddListener(() =>
            {
                DestroyOldUI();
                LoadNextStory(); // 直接加载下一个故事
            });
        }
    }

}
