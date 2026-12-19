using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Dialogue/Character Profile", fileName = "CharacterProfile")]
    public sealed class CharacterProfileData : ScriptableObject
    {
        public string characterId;
        public LocalizedText speakerName;
        public LocalizedText speakerRole;
        public Sprite portraitSprite;
        public string portraitKey;
        public Color frameAccentColor = new Color(0.18f, 0.85f, 1f, 1f);
        public float voicePitch = 1f;
    }
}
