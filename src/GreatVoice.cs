using UnityEngine;

namespace KnightCrest.Combat;

// The attack object disappears after 400 ms. Keep one independent voice per release.
public sealed class GreatVoice : MonoBehaviour
{
    internal static void Attach(Transform? group)
    {
        var step=group ? group!.Find("Knight Great Slash") : null;
        if(!step || step!.GetComponent<GreatVoice>())return;
        var sound=step.GetComponent<AudioSource>();
        if(sound && sound.clip && sound.clip.name=="KC Great Core")step.gameObject.AddComponent<GreatVoice>();
    }
    private AudioSource? step;
    private bool mutedByUs;
    private void OnEnable()
    {
        step=GetComponent<AudioSource>();
        if(!step || step!.mute || !step.clip || step.clip.name!="KC Great Core")return;
        var owner=new GameObject("KC Great Voice");
        try
        {
            owner.transform.position=transform.position;
            var voice=owner.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.outputAudioMixerGroup=step.outputAudioMixerGroup;
            voice.volume=step.volume;
            voice.pitch=step.pitch;
            voice.priority=step.priority;
            voice.clip=step.clip;
            voice.Play();
            if(!voice.isPlaying){Destroy(owner);return;}
            Destroy(owner,voice.clip.length/Mathf.Max(.1f,Mathf.Abs(voice.pitch))+.25f);
            step.mute=true;
            mutedByUs=true;
        }
        catch(System.Exception e){Destroy(owner); Debug.LogWarning(e.Message);}
    }
    private void OnDisable()
    {
        if(mutedByUs && step)step!.mute=false;
        mutedByUs=false;
    }
}
