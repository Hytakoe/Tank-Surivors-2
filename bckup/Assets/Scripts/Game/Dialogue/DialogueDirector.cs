using System;
using System.Collections.Generic;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Dialogue
{
    /// <summary>
    /// Управляет очередью и воспроизведением диалогов с персонажами
    /// (первый вход в Ангар, высадка на уровень, выход Финального босса, победа).
    /// </summary>
    public sealed class DialogueDirector
    {
        private readonly IPlatformService _platform;
        private DialogueSequenceData _activeSequence;
        private int _lineIndex;
        private Action _onSequenceCompleted;

        public bool IsPlaying => _activeSequence != null;

        public event Action<DialogueSequenceData, int> OnDialogueLineRequested;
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

            if (onlyIfUnseen && YG2.saves != null && YG2.saves.showOnlyNewDialogues &&
                YG2.saves.seenDialogueIds != null && YG2.saves.seenDialogueIds.Contains(seq.sequenceId))
            {
                onCompleted?.Invoke();
                return false;
            }

            _activeSequence = seq;
            _lineIndex = 0;
            _onSequenceCompleted = onCompleted;

            MarkSeen(seq.sequenceId);
            OnDialogueLineRequested?.Invoke(_activeSequence, _lineIndex);
            return true;
        }

        public void AdvanceLine()
        {
            if (_activeSequence == null) return;
            _lineIndex++;
            if (_lineIndex >= _activeSequence.lines.Length)
            {
                CompleteCurrent();
            }
            else
            {
                OnDialogueLineRequested?.Invoke(_activeSequence, _lineIndex);
            }
        }

        public void SkipAll()
        {
            if (_activeSequence == null) return;
            CompleteCurrent();
        }

        private void CompleteCurrent()
        {
            _activeSequence = null;
            _lineIndex = 0;
            Action cb = _onSequenceCompleted;
            _onSequenceCompleted = null;
            OnDialogueClosed?.Invoke();
            cb?.Invoke();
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
