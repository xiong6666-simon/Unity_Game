using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class ScoreEffect
{
    public string key;
    public float value;
}

[Serializable]
public class ScoreEntry
{
    public string key;
    public float value;
}

[Serializable]
public class ScoreSaveData
{
    public string createTime;
    public string saveTime;
    public List<ScoreEntry> scores = new List<ScoreEntry>();
}

public class ScoreManager : MonoBehaviour
{
    public DateTime startTime;
    public static ScoreManager Instance;

    [Header("配置参数")]
    public string scoreSaveFolder = "Scores"; // 保存目录（PersistentDataPath 下）
    public string scoreTypesResourcesPath = "DialogueConfigs/scoreTypes"; // Resources 下 scoreTypes.json 路径

    private Dictionary<string, float> scores = new Dictionary<string, float>(); // 总分
    private List<string> validScoreKeys = new List<string>();

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadScoreTypes();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // 从 scoreTypes.json 初始化分数字典
    private void LoadScoreTypes()
    {
        TextAsset jsonAsset = Resources.Load<TextAsset>(scoreTypesResourcesPath);
        if (jsonAsset == null)
        {
            Debug.LogError($"[ScoreManager] 未找到分数类型文件：Resources/{scoreTypesResourcesPath}.json");
            return;
        }

        try
        {
            var wrapper = JsonUtility.FromJson<ScoreTypesWrapper>(jsonAsset.text);
            validScoreKeys = new List<string>(wrapper.scoreTypes);

            // 初始化分数
            scores.Clear();
            foreach (var key in validScoreKeys)
            {
                if (!scores.ContainsKey(key))
                    scores[key] = 0f;
            }

            Debug.Log($"[ScoreManager] 成功加载分数类型：{string.Join(", ", validScoreKeys)}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ScoreManager] 解析分数类型失败：{e.Message}");
        }
    }

    [Serializable]
    private class ScoreTypesWrapper
    {
        public string[] scoreTypes;
    }

    // 应用选项的分数效果
    public void ApplyEffects(List<ScoreEffect> effects)
    {
        if (effects == null || effects.Count == 0) return;

        foreach (var effect in effects)
        {
            if (!validScoreKeys.Contains(effect.key))
            {
                Debug.LogWarning($"[ScoreManager] 无效分数类型：{effect.key}，已忽略");
                continue;
            }

            if (!scores.ContainsKey(effect.key))
                scores[effect.key] = 0f;

            scores[effect.key] += effect.value;
            Debug.Log($"[ScoreManager] {effect.key} 变化：{effect.value}, 当前总值：{scores[effect.key]}");
        }

    }


    // 自动保存分数到历史 JSON 文件
    public void SaveScoresToJson()
    {
        try
        {
            string folderPath = Path.Combine(Application.persistentDataPath, scoreSaveFolder);
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string filePath = Path.Combine(folderPath, $"score_{timestamp}.json");

            ScoreSaveData saveData = new ScoreSaveData
            {
                createTime = startTime.ToString("yyyy-MM-dd HH:mm:ss"),
                saveTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            foreach (var kvp in scores)
            {
                saveData.scores.Add(new ScoreEntry { key = kvp.Key, value = kvp.Value });
            }

            string json = JsonUtility.ToJson(saveData, true);
            File.WriteAllText(filePath, json);
            Debug.Log($"[ScoreManager] 分数已保存到：{filePath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ScoreManager] 保存分数失败：{e.Message}");
        }
    }

    // 获取指定分数
    public float GetScore(string key)
    {
        if (scores.ContainsKey(key))
            return scores[key];
        return 0f;
    }

    // 获取所有分数（拷贝）
    public Dictionary<string, float> GetAllScores()
    {
        return new Dictionary<string, float>(scores);
    }
}
