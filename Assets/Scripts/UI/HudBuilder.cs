using Drowned.Core;
using Drowned.Save;
using Drowned.World;
using UnityEngine;

namespace Drowned.UI
{
    /// <summary>
    /// Monta toda a HUD por código ao iniciar (SCRUM-140/141/142/156/157/170/171/179/181/182).
    /// Coloque em um objeto "HUD" na cena de jogo. Precisa do GameManagerBehaviour, BuildModeController e
    /// StructureSelector na cena. Os ícones dos recursos (SCRUM-127) vão no campo, na ordem energia, oxigênio, alimento.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class HudBuilder : MonoBehaviour
    {
        [Tooltip("Ícones na ordem: energia, oxigênio, alimento.")]
        [SerializeField] private Sprite[] _resourceIcons = new Sprite[3];

        public Canvas Canvas { get; private set; }
        public ToastView Toast { get; private set; }
        public ResearchPanelView ResearchPanel { get; private set; }
        public SpecialistPanelView SpecialistPanel { get; private set; }
        public PauseMenuView PauseMenu { get; private set; }
        public TutorialView Tutorial { get; private set; }

        private GameManager _game;

        /// <summary>Define os ícones por código (bootstrap da demo).</summary>
        public void Configure(Sprite[] resourceIcons) => _resourceIcons = resourceIcons ?? new Sprite[3];

        private void Start()
        {
            var gm = GameManagerBehaviour.Instance;
            if (gm == null || gm.Game == null)
            {
                Debug.LogError("HudBuilder: não há GameManagerBehaviour inicializado na cena.", this);
                enabled = false;
                return;
            }
            _game = gm.Game;
            var build = BuildModeController.Instance;
            var selector = StructureSelector.Instance;
            if (build == null || selector == null)
            {
                Debug.LogError("HudBuilder: precisa de BuildModeController e StructureSelector na cena.", this);
                enabled = false;
                return;
            }

            Canvas = UiKit.CreateCanvas("HUD");
            Canvas.transform.SetParent(transform, false);
            var root = Canvas.transform;

            // Ordem de criação = ordem de desenho (último por cima)
            ResearchPanel = Add<ResearchPanelView>("ResearchPanel");
            SpecialistPanel = Add<SpecialistPanelView>("SpecialistPanel");

            var resourceBar = Add<ResourceBarView>("ResourceBar");
            // Um painel por vez: eles ficam no mesmo lugar da tela (SCRUM-203)
            resourceBar.Build(root, _game, _resourceIcons,
                () => { SpecialistPanel.Close(); ResearchPanel.Toggle(); },
                () => { ResearchPanel.Close(); SpecialistPanel.Toggle(); });
            Add<PopulationView>("Population").Build(root, _game);
            var monumentPanel = Add<MonumentPanelView>("MonumentPanel");
            monumentPanel.Build(root, _game);
            var buildBar = Add<BuildBarView>("BuildBar");
            buildBar.Build(root, _game, build, selector);
            ResearchPanel.Build(root, _game);
            SpecialistPanel.Build(root, _game);
            Add<CrisisAlertView>("CrisisAlert").Build(root, _game);
            ObjectiveView objective = null; // criado mais abaixo; os alvos do tutorial só são lidos quando o passo aparece
            Tutorial = Add<TutorialView>("Tutorial");
            // Onde fica cada alvo da seta do tutorial (SCRUM-197)
            Tutorial.Build(root, _game, build, target => target switch
            {
                TutorialTarget.ResourceBar => resourceBar.ResourceGroups,
                TutorialTarget.SpeedButtons => new[] { resourceBar.SpeedGroup },
                TutorialTarget.HousingButton => new[] { buildBar.ButtonFor(Drowned.Resources.StructureCategory.Housing) },
                TutorialTarget.MonumentPanel => new[] { monumentPanel.Panel },
                TutorialTarget.ObjectivePanel => new[] { objective != null ? objective.Panel : null },
                TutorialTarget.ResearchButton => new[] { resourceBar.ResearchButton },
                TutorialTarget.SpecialistsButton => new[] { resourceBar.SpecialistsButton },
                TutorialTarget.ExpandButton => new[] { buildBar.LandButton },
                TutorialTarget.DayClock => new[] { resourceBar.DayGroup },
                TutorialTarget.HelpIcon => new[] { resourceBar.HelpIcon },
                _ => null,
            });
            Toast = Add<ToastView>("Toasts");
            Toast.Build(root);
            objective = Add<ObjectiveView>("Objective");
            objective.Build(root, _game, Toast);
            var eventView = Add<EventView>("Event");
            eventView.Build(root, _game, Toast);
            // Os dois nasceram depois do tutorial; descem para baixo dele, para o escurecimento cobri-los como o resto da HUD
            if (Tutorial.Root != null)
            {
                int at = Tutorial.Root.GetSiblingIndex();
                objective.Panel.SetSiblingIndex(at);
                eventView.Panel.SetSiblingIndex(at + 1);
            }
            PauseMenu = Add<PauseMenuView>("PauseMenu");
            PauseMenu.Build(root, _game, Toast);
            // Esc fecha primeiro o painel aberto; só sem painel é que abre o menu de pausa
            PauseMenu.TryCloseOverlay = () =>
            {
                if (ResearchPanel.IsOpen) { ResearchPanel.Close(); return true; }
                if (SpecialistPanel.IsOpen) { SpecialistPanel.Close(); return true; }
                return false;
            };
            Add<EndScreenView>("EndScreen").Build(root, _game);

            // Mensagens rápidas
            buildBar.OnExpandFailed += missing => Toast.Show($"Recursos insuficientes para expandir. Falta: {BuildBarView.CostText(missing)}", UiTheme.Danger);
            _game.Land.OnExpanded += _ => Toast.Show("Cúpula ampliada: há mais terreno para construir.", UiTheme.Positive, 4f);
            build.OnBuildFailed += (result, missing) =>
                Toast.Show(result == BuildResult.InsufficientResources ? $"Recursos insuficientes. Falta: {BuildBarView.CostText(missing)}" : result.Message(), UiTheme.Danger);
            selector.OnActionFailed += (result, missing) =>
                Toast.Show(result == BuildResult.InsufficientResources ? $"Recursos insuficientes. Falta: {BuildBarView.CostText(missing)}" : result.Message(), UiTheme.Danger);
            _game.Specialists.OnSpecialistUnlocked += s => Toast.Show($"Novo especialista: {s.DisplayName} ({s.BonusText})", UiTheme.Amber, 4f);
            _game.Research.OnResearched += t => Toast.Show($"Tecnologia concluída: {t.DisplayName}", UiTheme.Positive, 4f);
            _game.Monument.OnStageCompleted += i => Toast.Show($"Etapa do Monumento concluída: {_game.Monument.Data.Stages[i].DisplayName}", UiTheme.Amber, 4f);
            _game.Population.OnPopulationChanged += _ => { };
        }

        private T Add<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        private void Update()
        {
            if (_game == null || _game.IsOver) return;
            if (GameInput.F5Down)
            {
                SaveSystem.Save(_game, 1);
                Toast?.Show("Partida salva (F5)", UiTheme.Positive);
            }
        }
    }
}
