using System.Collections;
using System.IO;
using Drowned.Core;
using Drowned.UI;
using Drowned.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Drowned.Tests
{
    /// <summary>
    /// Tira prints da HUD e do menu principal em 1920×1080 para revisar o visual sem abrir o editor (SCRUM-192).
    /// <see cref="ExplicitAttribute"/>: não roda junto com os outros testes, só quando pedido pelo filtro:
    /// <code>
    /// Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter Drowned.Tests.HudScreenshotTests -testResults shots.xml -logFile -
    /// </code>
    /// Precisa de placa de vídeo (não usar -nographics). Os PNGs vão para <c>Logs/Screenshots/</c> (ignorado pelo Git; a pasta Temp é apagada quando o Unity fecha).
    /// </summary>
    [Explicit("Gera prints para revisão visual; rodar com -testFilter")]
    public class HudScreenshotTests
    {
        private const int Width = 1920;
        private const int Height = 1080;

        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Screenshots"));

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go.transform.parent == null) Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Print_da_HUD()
        {
            var scene = SceneManager.CreateScene("ShotHud");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            // Um dia simulado para a HUD ter taxas e números reais
            var gm = GameManagerBehaviour.Instance;
            Assert.IsNotNull(gm);
            gm.Game.Clock.Advance(gm.Game.Clock.SecondsPerDay);
            yield return new WaitForSecondsRealtime(0.5f); // fade de cor dos botões
            Capture("hud.png");
        }

        [UnityTest]
        public IEnumerator Print_dos_especialistas_na_cidade()
        {
            var scene = SceneManager.CreateScene("ShotSpecialists");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var gm = GameManagerBehaviour.Instance;
            Assert.IsNotNull(gm);
            // Libera os 4 especialistas pelo mesmo caminho do save (SCRUM-152)
            var ids = new System.Collections.Generic.List<string>();
            foreach (var s in gm.Game.Specialists.All) ids.Add(s.Id);
            gm.Game.Specialists.Restore(ids);
            yield return new WaitForSecondsRealtime(1.5f); // espalham um pouco
            var walkers = GameObject.Find("Inhabitants");
            Assert.IsNotNull(walkers, "sem Inhabitants");
            Vector3 c = Vector3.zero;
            int n = 0;
            foreach (Transform t in walkers.transform) { c += t.position; n++; }
            Assert.Greater(n, 0, "nenhum mergulhador");
            var cam = Camera.main;
            cam.transform.position = new Vector3(c.x / n, c.y / n, cam.transform.position.z);
            cam.orthographicSize = 2.2f;
            Capture("especialistas.png");
        }

        /// <summary>Painel de pesquisa aberto: cada tecnologia na própria linha (SCRUM-201).</summary>
        [UnityTest]
        public IEnumerator Print_do_painel_de_pesquisa()
        {
            var scene = SceneManager.CreateScene("ShotResearch");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var panel = Object.FindAnyObjectByType<ResearchPanelView>();
            Assert.IsNotNull(panel, "sem ResearchPanelView");
            panel.Open();
            yield return new WaitForSecondsRealtime(0.5f); // layout e fade de cor dos botões
            Capture("pesquisa.png");
        }

        /// <summary>
        /// Pesquisa com Laboratório: uma tecnologia pausada com a barra onde parou, outra em andamento com pontos
        /// e previsão (SCRUM-207).
        /// </summary>
        [UnityTest]
        public IEnumerator Print_da_pesquisa_em_andamento()
        {
            var scene = SceneManager.CreateScene("ShotResearchRunning");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var tutorial = Object.FindAnyObjectByType<TutorialView>();
            if (tutorial != null && tutorial.Sequence != null) tutorial.Sequence.Skip();
            yield return null;

            var game = GameManagerBehaviour.Instance.Game;
            var lab = game.Rules.FindStructure("lab");
            Assert.IsNotNull(lab, "sem Laboratório nas regras");
            bool placed = false;
            for (int x = 0; x < game.Grid.Width && !placed; x++)
                for (int y = 0; y < game.Grid.Height && !placed; y++)
                    if (game.Structures.CanBuild(lab, x, y, out _) != BuildResult.InvalidPosition && game.Structures.PlaceFree(lab, x, y) != null)
                        placed = true;
            Assert.IsTrue(placed, "não achou lugar para o Laboratório");
            Assert.Greater(game.Research.PointsPerDay, 0f);

            var first = game.Research.All[0];
            var second = game.Research.All[1];
            var third = game.Research.All[2];
            game.Clock.SetSpeed(GameSpeed.Normal);
            Assert.IsTrue(game.Research.StartResearch(first));
            game.Clock.Advance(game.Clock.SecondsPerDay * 0.5f);
            Assert.IsTrue(game.Research.StartResearch(second));
            game.Clock.Advance(game.Clock.SecondsPerDay * 0.5f);
            Assert.Greater(game.Research.PointsIn(first), 0f, "a primeira guardou o progresso");
            Assert.Greater(game.Research.PointsIn(second), 0f);

            // Segundo Laboratório: segunda vaga, duas pesquisas ao mesmo tempo (SCRUM-209)
            placed = false;
            for (int x = 0; x < game.Grid.Width && !placed; x++)
                for (int y = 0; y < game.Grid.Height && !placed; y++)
                    if (game.Structures.PlaceFree(lab, x, y) != null) placed = true;
            Assert.IsTrue(placed, "não achou lugar para o segundo Laboratório");
            Assert.AreEqual(2, game.Research.Slots);
            Assert.IsTrue(game.Research.StartResearch(third));
            game.Clock.Advance(game.Clock.SecondsPerDay * 0.5f);
            Assert.AreEqual(2, game.Research.Active.Count);

            var panel = Object.FindAnyObjectByType<ResearchPanelView>();
            panel.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("pesquisa-andamento.png");
        }

        /// <summary>Obra do Monumento ligada: trabalhadores na borda, soltando faíscas (SCRUM-208).</summary>
        [UnityTest]
        public IEnumerator Print_dos_trabalhadores_na_obra()
        {
            var scene = SceneManager.CreateScene("ShotWorkers");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var tutorial = Object.FindAnyObjectByType<TutorialView>();
            if (tutorial != null && tutorial.Sequence != null) tutorial.Sequence.Skip();
            yield return null;

            var game = GameManagerBehaviour.Instance.Game;
            game.Population.SetPopulation(12);
            game.Resources.Add(new Drowned.Resources.ResourceBundle(500f, 500f, 500f));
            game.Monument.SetActive(true);
            game.Clock.SetSpeed(GameSpeed.Fastest);
            yield return new WaitForSecondsRealtime(9f); // tempo de andarem até o Monumento
            Assert.IsFalse(game.Monument.DrainPerDay.IsZero, "a obra deveria estar recebendo recursos");

            var cam = Camera.main;
            var monument = GameObject.Find("Monument");
            Assert.IsNotNull(monument);
            cam.transform.position = new Vector3(monument.transform.position.x, monument.transform.position.y, cam.transform.position.z);
            cam.orthographicSize = 3.2f;
            Capture("obra-trabalhadores.png");
        }

        /// <summary>Painel do objetivo atual e uma oferta de evento na tela (SCRUM-211).</summary>
        [UnityTest]
        public IEnumerator Print_do_objetivo_e_do_evento()
        {
            var scene = SceneManager.CreateScene("ShotObjectiveEvent");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var tutorial = Object.FindAnyObjectByType<TutorialView>();
            if (tutorial != null && tutorial.Sequence != null) tutorial.Sequence.Skip();
            yield return null;

            var game = GameManagerBehaviour.Instance.Game;
            Assert.Greater(game.Objectives.All.Count, 0, "objetivos vêm da planilha");
            Assert.Greater(game.Events.All.Count, 0, "eventos vêm da planilha");
            Assert.IsNotNull(game.Objectives.Current);

            GameEventConfig offer = null, notice = null;
            foreach (var e in game.Events.All)
            {
                if (e.IsOffer && offer == null) offer = e;
                if (!e.IsOffer && notice == null) notice = e;
            }
            Assert.IsNotNull(offer, "nenhum evento com custo na planilha");
            Assert.IsNotNull(notice, "nenhum evento sem custo na planilha");

            game.Events.Trigger(notice);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("evento-aviso.png");
            game.Events.Trigger(offer);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("evento-oferta.png");
        }

        /// <summary>Compra de terras: cidade na cúpula inicial e depois de expandir, com a grade de construção ligada (SCRUM-212).</summary>
        [UnityTest]
        public IEnumerator Print_da_expansao_da_cupula()
        {
            var scene = SceneManager.CreateScene("ShotLand");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var tutorial = Object.FindAnyObjectByType<TutorialView>();
            if (tutorial != null && tutorial.Sequence != null) tutorial.Sequence.Skip();
            yield return null;

            var game = GameManagerBehaviour.Instance.Game;
            Assert.IsTrue(game.Land.HasStages, "etapas de terra vêm da planilha");
            Assert.AreEqual(0, game.Land.Level);
            int before = game.Grid.BuildableCount;
            var cam = Camera.main;
            cam.orthographicSize = 7.5f;
            BuildModeController.Instance.Select(game.Rules.FindStructure("housing")); // mostra a grade da área construível
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("terras-antes.png");

            Assert.IsFalse(game.Land.TryExpand(out var missing), "sem saldo no começo");
            Assert.IsFalse(missing.IsZero);
            game.Resources.Add(game.Land.Next.Cost);
            Assert.IsTrue(game.Land.TryExpand(out _));
            Assert.AreEqual(1, game.Land.Level);
            Assert.Greater(game.Grid.BuildableCount, before, "mais células construíveis");
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("terras-depois.png");
            BuildModeController.Instance.Cancel();
        }

        /// <summary>Painel de especialistas aberto: os 4 em linhas separadas (SCRUM-201).</summary>
        [UnityTest]
        public IEnumerator Print_do_painel_de_especialistas()
        {
            var scene = SceneManager.CreateScene("ShotSpecialistPanel");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var panel = Object.FindAnyObjectByType<SpecialistPanelView>();
            Assert.IsNotNull(panel, "sem SpecialistPanelView");
            panel.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("painel-especialistas.png");
        }

        /// <summary>Ícones "?" na HUD e o balão de um deles aberto (SCRUM-204).</summary>
        [UnityTest]
        public IEnumerator Print_da_ajuda()
        {
            var scene = SceneManager.CreateScene("ShotHelp");
            SceneManager.SetActiveScene(scene);
            yield return null;
            new GameObject("DemoBootstrap").AddComponent<DemoBootstrap>();
            for (int i = 0; i < 10; i++) yield return null;
            var tutorial = Object.FindAnyObjectByType<TutorialView>();
            if (tutorial != null && tutorial.Sequence != null) tutorial.Sequence.Skip();
            yield return null;

            var hints = Object.FindObjectsByType<HelpHint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.GreaterOrEqual(hints.Length, 7, "um \"?\" por ponto da HUD");
            HelpHint construction = null;
            foreach (var h in hints)
            {
                Assert.IsFalse(string.IsNullOrEmpty(h.Message), "ícone de ajuda sem texto");
                if (h.Message.Contains("Câmera")) construction = h;
            }
            Assert.IsNotNull(construction, "sem ajuda da barra de construção");
            // Prints passam o canvas para Screen Space Camera dentro de Capture; abre o balão depois disso
            Capture("ajuda-icones.png");
            construction.Show();
            yield return null;
            Capture("ajuda-balao.png");
        }

        [UnityTest]
        public IEnumerator Print_do_menu_principal()
        {
            var scene = SceneManager.CreateScene("ShotMenu");
            SceneManager.SetActiveScene(scene);
            yield return null;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            new GameObject("MainMenu").AddComponent<MainMenuView>();
            yield return new WaitForSecondsRealtime(0.5f); // fade de cor dos botões
            Capture("menu.png");
        }

        /// <summary>Passa os canvases para Screen Space Camera, renderiza a câmera principal num RenderTexture e grava o PNG.</summary>
        private static void Capture(string fileName)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam, "sem Main Camera");
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                // Em batch a "tela" é virtual e pequena; fixa a escala para a UI sair 1:1 com a imagem.
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = Width / UiTheme.ReferenceResolution.x;
                }
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.pixelPerfect = true;
                canvas.worldCamera = cam;
                canvas.planeDistance = cam.nearClipPlane + 1f;
                canvas.sortingOrder = 32000; // no jogo a HUD é overlay e fica sempre por cima do mundo
            }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = (float)Width / Height; // em batch a tela virtual não é 16:9
            foreach (var v in Object.FindObjectsByType<Drowned.World.ScreenVignette>(FindObjectsSortMode.None)) v.Follow();
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            cam.targetTexture = previous;
            cam.ResetAspect();

            Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, fileName);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Debug.Log("[Screenshot] " + path);
        }
    }
}
