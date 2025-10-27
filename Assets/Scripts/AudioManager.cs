using System;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("音频混合器（可选）")]
    public AudioMixerGroup bgmMixerGroup;
    public AudioMixerGroup sfxMixerGroup;

    private AudioSource bgmSource; // BGM音频源
    private AudioSource[] sfxSources; // 音效音频源（多个，避免冲突）
    private int currentSfxIndex = 0; // 当前使用的音效索引

    void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitAudioSources();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // 初始化音频源
    private void InitAudioSources()
    {
        // BGM源（1个，循环播放）
        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.outputAudioMixerGroup = bgmMixerGroup;
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;

        // 音效源（3个，轮流使用）
        sfxSources = new AudioSource[3];
        for (int i = 0; i < sfxSources.Length; i++)
        {
            sfxSources[i] = gameObject.AddComponent<AudioSource>();
            sfxSources[i].outputAudioMixerGroup = sfxMixerGroup;
            sfxSources[i].playOnAwake = false;
            sfxSources[i].loop = false;
        }
    }

    // 【对外接口】播放BGM
    public void PlayBGM(string resourcesPath, float volume = 1f, bool loop = true)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return;

        // 加载音频
        AudioClip clip = Resources.Load<AudioClip>(resourcesPath);
        if (clip == null)
        {
            Debug.LogError($"[AudioManager] 未找到BGM：Resources/Audio/{resourcesPath}");
            return;
        }

        // 播放
        bgmSource.clip = clip;
        bgmSource.volume = Mathf.Clamp01(volume);
        bgmSource.loop = loop;
        bgmSource.Play();
        Debug.Log($"[AudioManager] 播放BGM：{clip.name}");
    }

    // 【对外接口】播放音效
    public void PlaySoundEffect(string resourcesPath, float volume = 1f)
    {
        if (string.IsNullOrEmpty(resourcesPath)) return;

        // 加载音频
        AudioClip clip = Resources.Load<AudioClip>(resourcesPath);
        if (clip == null)
        {
            Debug.LogError($"[AudioManager] 未找到音效：Resources/Audio/{resourcesPath}");
            return;
        }

        // 轮流使用音效源
        AudioSource source = sfxSources[currentSfxIndex];
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.Play();

        // 更新索引（循环）
        currentSfxIndex = (currentSfxIndex + 1) % sfxSources.Length;
        Debug.Log($"[AudioManager] 播放音效：{clip.name}");
    }

    // 【对外接口】停止BGM
    public void StopBGM()
    {
        if (bgmSource.isPlaying)
        {
            bgmSource.Stop();
        }
    }

    // 【对外接口】暂停/恢复BGM
    public void PauseBGM(bool pause)
    {
        if (pause && bgmSource.isPlaying)
            bgmSource.Pause();
        else if (!pause && !bgmSource.isPlaying)
            bgmSource.UnPause();
    }
}