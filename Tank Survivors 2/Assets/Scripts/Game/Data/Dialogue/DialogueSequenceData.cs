using System;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct DialogueLineData
    {
        public CharacterProfileData speaker;
        public LocalizedText text;
        public string portraitKey;
    }

    [CreateAssetMenu(menuName = "TS2/Dialogue/Dialogue Sequence", fileName = "DialogueSequence")]
    public sealed class DialogueSequenceData : ScriptableObject
    {
        public string sequenceId;
        public bool pauseGameplayDuringDialogue = true;
        public DialogueLineData[] lines;
    }
}
