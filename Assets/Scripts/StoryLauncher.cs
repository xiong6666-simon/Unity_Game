using UnityEngine;

public class StoryLauncher : MonoBehaviour
{
    void Start()
    {
        DialogueManager.Instance.LoadAndSwitchStory(
            "C5",                      // 故事ID，要和 JSON 里 storyId 对应
            "DialogueConfigs/C5",   // 对话 JSON 路径（不带 .json）
            "DialogueConfigs/scoreTypes" // 分数类型 JSON 路径
        );
    }
}
