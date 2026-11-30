using System;
using Lochness.Events;

namespace Lochness.Quests
{
    public enum QuestState { Active, Completed }

    /// <summary>Runtime state of a started quest: progress per objective. Created by <see cref="QuestManager"/>.</summary>
    public sealed class Quest
    {
        private readonly int[] _progress;
        private readonly Action<int>[] _handlers;

        public QuestDefinition Definition { get; }
        public QuestState State { get; internal set; }
        public bool IsCompleted => State == QuestState.Completed;
        public int ObjectiveCount => _progress.Length;

        internal Quest(QuestDefinition definition)
        {
            Definition = definition;
            int n = definition.Objectives.Count;
            _progress = new int[n];
            _handlers = new Action<int>[n];
        }

        public QuestObjective GetObjective(int index) => Definition.Objectives[index];
        public int GetProgress(int index) => _progress[index];
        public int GetRequired(int index) => Definition.Objectives[index].required;
        public bool IsObjectiveDone(int index) => _progress[index] >= GetRequired(index);

        public bool AllObjectivesDone
        {
            get
            {
                if (_progress.Length == 0) return false; // such a quest is completed by hand only
                for (int i = 0; i < _progress.Length; i++)
                    if (!IsObjectiveDone(i)) return false;
                return true;
            }
        }

        /// <summary>Adds progress (clamped to 0..required). True if the value changed.</summary>
        internal bool AddProgress(int index, int amount)
        {
            int old = _progress[index];
            int value = Math.Clamp(old + amount, 0, GetRequired(index));
            _progress[index] = value;
            return value != old;
        }

        internal void Subscribe(Action<int, int> onEvent)
        {
            for (int i = 0; i < _progress.Length; i++)
            {
                GameEvent e = GetObjective(i).progressEvent;
                if (e == null) continue;
                int index = i;
                _handlers[i] = amount => onEvent(index, amount);
                e.Raised += _handlers[i];
            }
        }

        internal void Unsubscribe()
        {
            for (int i = 0; i < _handlers.Length; i++)
            {
                if (_handlers[i] == null) continue;
                GameEvent e = GetObjective(i).progressEvent;
                if (e != null) e.Raised -= _handlers[i];
                _handlers[i] = null;
            }
        }
    }
}
