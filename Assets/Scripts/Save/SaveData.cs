using System;
using System.Collections.Generic;
using Drowned.Resources;

namespace Drowned.Save
{
    /// <summary>
    /// Foto da partida para gravar em JSON com <c>JsonUtility</c> (SCRUM-176). Só dados, sem lógica.
    /// Campos públicos porque é o que o JsonUtility serializa.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>2: etapa das terras (<c>landLevel</c>). Saves da versão 1 carregam com a área toda liberada.</summary>
        public const int CurrentVersion = 2;

        [Serializable]
        public class ClockSave
        {
            public int day = 1;
            public int tickOfDay;
            public double simulatedSeconds;
            public double playedSeconds;
        }

        [Serializable]
        public class StructureSave
        {
            public string id;
            public int x;
            public int y;
            public int level = 1;
        }

        [Serializable]
        public class ResearchSave
        {
            public List<string> researched = new List<string>();
            public string current;
            public float currentPoints;
            public float storedPoints;
            /// <summary>Pontos investidos em cada tecnologia não concluída (SCRUM-207). Vazio em saves antigos.</summary>
            public List<TechProgress> progress = new List<TechProgress>();
            /// <summary>Pesquisas em andamento, em ordem (SCRUM-209). Vazio em saves antigos: vale <c>current</c>.</summary>
            public List<string> active = new List<string>();
        }

        [Serializable]
        public class TechProgress
        {
            public string id;
            public float points;
        }

        [Serializable]
        public class MonumentSave
        {
            public int stage;
            public ResourceBundle delivered;
            public bool active;
        }

        [Serializable]
        public class StatsSave
        {
            public int peakPopulation;
            public int structuresBuilt;
            public int upgradesDone;
            public int technologiesResearched;
            public int monumentStagesCompleted;
        }

        [Serializable]
        public class ModifierSave
        {
            public string id;
            public int daysLeft;
        }

        /// <summary>Estado dos eventos aleatórios (SCRUM-211). <c>nextDay</c> 0 = save antigo, sem esse estado.</summary>
        [Serializable]
        public class EventsSave
        {
            public int nextDay;
            public string pendingOffer;
            public List<ModifierSave> modifiers = new List<ModifierSave>();
        }

        public int version = CurrentVersion;
        /// <summary>Data/hora da gravação em ISO 8601, para o menu "Continuar".</summary>
        public string savedAt;

        public ClockSave clock = new ClockSave();
        public ResourceBundle stock;
        public int population;
        public List<StructureSave> structures = new List<StructureSave>();
        public List<string> specialists = new List<string>();
        public ResearchSave research = new ResearchSave();
        public MonumentSave monument = new MonumentSave();
        public int collapseDays;
        public StatsSave stats = new StatsSave();
        /// <summary>Etapa das terras compradas (SCRUM-212).</summary>
        public int landLevel;
        /// <summary>Quantos objetivos já foram cumpridos (SCRUM-211).</summary>
        public int objectivesCompleted;
        public EventsSave events = new EventsSave();
    }
}
