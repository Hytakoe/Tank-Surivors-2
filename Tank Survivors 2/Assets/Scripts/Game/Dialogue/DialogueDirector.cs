using System;
using System.Collections.Generic;
using Game.Data;
using Game.Meta;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Dialogue
{
    /// <summary>
    /// Универсальная реплика диалога (подходит как для ScriptableObject-сцен, так и для процедурных последовательностей
    /// обучения и предупреждений о боссе без создания ScriptableObject в рантайме).
    /// </summary>
    public struct RuntimeDialogueLine
    {
        public string SpeakerNameLocKey;
        public string SpeakerRoleLocKey;
        public string TextLocKey;
        public string TextFormatArg0;
        public string DirectSpeakerName;
        public string DirectSpeakerRole;
        public string DirectText;
        public string PortraitKey;
        public Sprite OverrideSprite;
        public Color AccentColor;
    }

    /// <summary>
    /// Управляет очередью и воспроизведением диалогов с персонажами и боссами
    /// (первый вход в Ангар, обучение управлению, высадка на уровень, выход босса и таймер, победа).
    /// </summary>
    public sealed class DialogueDirector
    {
        private static readonly Color DefaultCyan = new Color(0.055f, 0.647f, 0.914f, 1f);
        private static readonly Color DefaultDanger = new Color(0.937f, 0.267f, 0.267f, 1f);
        private static readonly Color DefaultGold = new Color(0.984f, 0.749f, 0.141f, 1f);
        private static readonly Color DefaultGreen = new Color(0.063f, 0.725f, 0.506f, 1f);

        private readonly IPlatformService _platform;
        private readonly List<RuntimeDialogueLine> _runtimeLines = new List<RuntimeDialogueLine>(8);
        private readonly List<RuntimeDialogueLine> _droneDialogueBuffer = new List<RuntimeDialogueLine>(4);

        private DialogueSequenceData _activeSequence;
        private bool _usingRuntimeLines;
        private int _lineIndex;
        private Action _onSequenceCompleted;

        public bool IsPlaying => _activeSequence != null || _usingRuntimeLines;
        public int CurrentLineIndex => _lineIndex;
        public int TotalLineCount => _usingRuntimeLines
            ? _runtimeLines.Count
            : (_activeSequence != null && _activeSequence.lines != null ? _activeSequence.lines.Length : 0);
        public bool IsCurrentLineLast => TotalLineCount > 0 && _lineIndex >= TotalLineCount - 1;

        public event Action<DialogueSequenceData, int> OnDialogueLineRequested;
        public event Action<RuntimeDialogueLine, int, int> OnResolvedLineRequested;
        public event Action OnDialogueClosed;

        public DialogueDirector(IPlatformService platform)
        {
            _platform = platform;
        }

        public bool TryPlaySequence(DialogueSequenceData seq, bool onlyIfUnseen, Action onCompleted = null)
        {
            if (seq == null || seq.lines == null || seq.lines.Length == 0)
            {
                onCompleted?.Invoke();
                return false;
            }

            if (onlyIfUnseen && IsSequenceSeen(seq.sequenceId))
            {
                onCompleted?.Invoke();
                return false;
            }

            _activeSequence = seq;
            _usingRuntimeLines = false;
            _runtimeLines.Clear();
            _lineIndex = 0;
            _onSequenceCompleted = onCompleted;

            MarkSeen(seq.sequenceId);
            EmitCurrentLine();
            return true;
        }

        public bool TryPlayRuntimeSequence(string sequenceId, IReadOnlyList<RuntimeDialogueLine> lines, bool onlyIfUnseen, Action onCompleted = null)
        {
            if (lines == null || lines.Count == 0)
            {
                onCompleted?.Invoke();
                return false;
            }

            if (onlyIfUnseen && IsSequenceSeen(sequenceId))
            {
                onCompleted?.Invoke();
                return false;
            }

            _activeSequence = null;
            _usingRuntimeLines = true;
            _runtimeLines.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                _runtimeLines.Add(lines[i]);
            }
            _lineIndex = 0;
            _onSequenceCompleted = onCompleted;

            if (!string.IsNullOrEmpty(sequenceId))
            {
                MarkSeen(sequenceId);
            }
            EmitCurrentLine();
            return true;
        }

        public void AdvanceLine()
        {
            if (!IsPlaying) return;

            int total = TotalLineCount;
            _lineIndex++;
            if (_lineIndex >= total)
            {
                CompleteCurrent();
            }
            else
            {
                EmitCurrentLine();
            }
        }

        public void SkipAll()
        {
            if (!IsPlaying) return;
            CompleteCurrent();
        }

        public void Cancel()
        {
            if (!IsPlaying) return;
            _activeSequence = null;
            _usingRuntimeLines = false;
            _runtimeLines.Clear();
            _lineIndex = 0;
            _onSequenceCompleted = null;
            OnDialogueClosed?.Invoke();
        }

        public void RefreshCurrentLine()
        {
            if (!IsPlaying) return;
            EmitCurrentLine();
        }

        public bool TryGetCurrentResolvedLine(out RuntimeDialogueLine resolved)
        {
            resolved = default;
            if (!IsPlaying) return false;

            if (_usingRuntimeLines)
            {
                if (_lineIndex < 0 || _lineIndex >= _runtimeLines.Count) return false;
                resolved = _runtimeLines[_lineIndex];
                return true;
            }

            if (_activeSequence == null || _activeSequence.lines == null ||
                _lineIndex < 0 || _lineIndex >= _activeSequence.lines.Length)
            {
                return false;
            }

            DialogueLineData line = _activeSequence.lines[_lineIndex];
            CharacterProfileData sp = line.speaker;
            string charId = sp != null ? sp.characterId : null;
            string explicitKey = !string.IsNullOrEmpty(line.portraitKey)
                ? line.portraitKey
                : (sp != null ? sp.portraitKey : null);

            string portraitKey = DialoguePortraitProvider.ResolveForAssetLine(_activeSequence.sequenceId, charId, explicitKey);
            Color accent = DefaultCyan;
            if (sp != null)
            {
                if (string.Equals(charId, "char_hive", StringComparison.OrdinalIgnoreCase)) accent = DefaultDanger;
                else if (string.Equals(charId, "char_engineer", StringComparison.OrdinalIgnoreCase)) accent = DefaultGold;
                else if (string.Equals(charId, "char_valkyrie", StringComparison.OrdinalIgnoreCase)) accent = DefaultGreen;
                else if (string.Equals(portraitKey, DialoguePortraitProvider.CommanderAlert, StringComparison.Ordinal)) accent = DefaultDanger;
                else if (sp.frameAccentColor.a > 0.05f) accent = sp.frameAccentColor;
            }

            resolved = new RuntimeDialogueLine
            {
                DirectSpeakerName = sp != null ? sp.speakerName.Get() : string.Empty,
                DirectSpeakerRole = sp != null ? sp.speakerRole.Get() : string.Empty,
                DirectText = line.text.Get() ?? string.Empty,
                PortraitKey = portraitKey,
                OverrideSprite = sp != null ? sp.portraitSprite : null,
                AccentColor = accent
            };
            return true;
        }

        public bool TryPlayFirstDroneShardDialogue(FeatureUnlockService unlocks, Action onCompleted = null)
        {
            if (YG2.saves == null || YG2.saves.hasSeenDroneShardDialogue || IsPlaying)
            {
                onCompleted?.Invoke();
                return false;
            }

            if (unlocks != null)
            {
                unlocks.MarkDroneShardDialogueSeen();
            }
            else
            {
                YG2.saves.hasSeenDroneShardDialogue = true;
                _platform?.SaveProgress(true);
            }

            _droneDialogueBuffer.Clear();
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "drone_shard_dlg_line1",
                PortraitKey = DialoguePortraitProvider.EngineerNeutral,
                AccentColor = DefaultGold
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = "drone_shard_dlg_line2",
                PortraitKey = DialoguePortraitProvider.CommanderNeutral,
                AccentColor = DefaultCyan
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "drone_shard_dlg_line3",
                PortraitKey = DialoguePortraitProvider.EngineerHappy,
                AccentColor = DefaultGreen
            });

            return TryPlayRuntimeSequence(null, _droneDialogueBuffer, false, onCompleted);
        }

        public bool TryPlayDroneHangarTutorialDialogue(FeatureUnlockService unlocks, Action onCompleted = null)
        {
            if (YG2.saves == null || !YG2.saves.dronesUnlocked || YG2.saves.hasCompletedDroneHangarTutorial || IsPlaying)
            {
                onCompleted?.Invoke();
                return false;
            }

            if (unlocks != null)
            {
                unlocks.MarkDroneHangarTutorialCompleted();
            }
            else
            {
                YG2.saves.hasCompletedDroneHangarTutorial = true;
                _platform?.SaveProgress(true);
            }

            _droneDialogueBuffer.Clear();
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = "drone_hangar_tut_line1",
                PortraitKey = DialoguePortraitProvider.CommanderNeutral,
                AccentColor = DefaultCyan
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "drone_hangar_tut_line2",
                PortraitKey = DialoguePortraitProvider.EngineerNeutral,
                AccentColor = DefaultGold
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "drone_hangar_tut_line3",
                PortraitKey = DialoguePortraitProvider.EngineerHappy,
                AccentColor = DefaultGreen
            });

            return TryPlayRuntimeSequence(null, _droneDialogueBuffer, false, onCompleted);
        }

        public bool TryPlaySkillTreeTutorialDialogue(FeatureUnlockService unlocks, Action onCompleted = null)
        {
            if (YG2.saves == null || YG2.saves.hasSeenSkillTreeTutorial || IsPlaying)
            {
                onCompleted?.Invoke();
                return false;
            }
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.SkillTree))
            {
                onCompleted?.Invoke();
                return false;
            }

            if (unlocks != null)
            {
                unlocks.MarkSkillTreeTutorialSeen();
            }
            else
            {
                YG2.saves.hasSeenSkillTreeTutorial = true;
                _platform?.SaveProgress(true);
            }

            _droneDialogueBuffer.Clear();
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = "skill_tree_tut_line1",
                PortraitKey = DialoguePortraitProvider.CommanderNeutral,
                AccentColor = DefaultCyan
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "skill_tree_tut_line2",
                PortraitKey = DialoguePortraitProvider.EngineerNeutral,
                AccentColor = DefaultGold
            });
            _droneDialogueBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "skill_tree_tut_line3",
                PortraitKey = DialoguePortraitProvider.EngineerHappy,
                AccentColor = DefaultGreen
            });

            return TryPlayRuntimeSequence(null, _droneDialogueBuffer, false, onCompleted);
        }

        private void EmitCurrentLine()
        {
            if (!_usingRuntimeLines && _activeSequence != null)
            {
                OnDialogueLineRequested?.Invoke(_activeSequence, _lineIndex);
            }

            if (TryGetCurrentResolvedLine(out RuntimeDialogueLine resolved))
            {
                OnResolvedLineRequested?.Invoke(resolved, _lineIndex, TotalLineCount);
            }
        }

        private void CompleteCurrent()
        {
            _activeSequence = null;
            _usingRuntimeLines = false;
            _runtimeLines.Clear();
            _lineIndex = 0;
            Action cb = _onSequenceCompleted;
            _onSequenceCompleted = null;
            OnDialogueClosed?.Invoke();
            cb?.Invoke();
        }

        private static bool IsSequenceSeen(string seqId)
        {
            return !string.IsNullOrEmpty(seqId) &&
                   YG2.saves != null &&
                   YG2.saves.showOnlyNewDialogues &&
                   YG2.saves.seenDialogueIds != null &&
                   YG2.saves.seenDialogueIds.Contains(seqId);
        }

        private void MarkSeen(string seqId)
        {
            if (string.IsNullOrEmpty(seqId) || YG2.saves == null) return;
            if (YG2.saves.seenDialogueIds == null) YG2.saves.seenDialogueIds = new List<string>();
            if (!YG2.saves.seenDialogueIds.Contains(seqId))
            {
                YG2.saves.seenDialogueIds.Add(seqId);
                _platform?.SaveProgress(false);
            }
        }
    }
}
