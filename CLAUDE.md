# CLAUDE.md — convenções do projeto Drowned

Jogo city-sim subaquático em Unity 2D. GDD em `docs/GDD-Drowned.pdf`. Quadro: Jira `SCRUM`, site drowned-cg.atlassian.net, board 1.

## Papel da IA neste repositório

A IA escreve e prepara; a pessoa abre no editor e decide.

- **Escreve:** C# em `Assets/Scripts`, testes EditMode em `Assets/Tests/EditMode` (e o smoke test PlayMode em `Assets/Tests/PlayMode`), scripts Python de Blender em `tools/blender`, ícones, sons, planilha de balanceamento, documentação, descrições de aceite no Jira.
- **Pode criar e editar cenas e prefabs** (`*.unity`, `*.prefab`) quando a tarefa pedir, montando por código ou escrevendo o YAML, e validando com o smoke test PlayMode (decisão de 04/11/2026). **Nunca edita:** `ProjectSettings/` e `Packages/manifest.json` (a não ser que a tarefa seja exatamente essa e a pessoa tenha pedido).
- **Nunca commita em `main`.** Branch por tarefa com o nome da chave Jira (`SCRUM-124-gameclock`), PR com descrição curta apontando a issue.
- Antes de começar uma tarefa, a issue precisa ter **descrição de aceite** no Jira. Se não tiver, a IA escreve primeiro e só depois codifica.
- Ao abrir o PR, comenta na issue do Jira com o link.

## Versões

Unity **6000.6.7f1** (Universal 2D). Blender **5.2 LTS**. Conferir `ProjectSettings/ProjectVersion.txt` antes de sugerir API.

## Organização do código

```
Assets/Scripts/
  Core/        GameClock, GameSpeed, GameManager, eventos globais
  World/       Grid/Tilemap, colocação de estruturas, câmera 2D
  Resources/   ResourceManager, StructureData (ScriptableObject), custos
  Population/  PopulationManager, SpecialistManager
  Research/    ResearchManager, TechnologyData
  Monument/    MonumentManager, etapas
  UI/          HUD, painéis, menus, alertas
  Save/        SaveSystem (JSON)
```

Regras:

- **Lógica pura separada do MonoBehaviour.** Cada sistema tem uma classe C# simples testável (ex.: `GameClock`) e um componente fino (ex.: `GameClockBehaviour`) que só faz a ponte com `Update()` e a cena. Testes cobrem a classe pura.
- Assembly definitions: `Drowned.Runtime` (em `Assets/Scripts`), `Drowned.Tests.EditMode` (em `Assets/Tests/EditMode`) e `Drowned.Tests.PlayMode` (em `Assets/Tests/PlayMode`, só o smoke test da demo). Não criar outros sem combinar.
- Namespace raiz `Drowned`, um sub-namespace por pasta (`Drowned.Core`, `Drowned.World`...).
- Nomes: classes e métodos em PascalCase, campos privados `_camelCase`, campos serializados `[SerializeField] private tipo nome`. Constantes `PascalCase`.
- Comentários e strings de UI em **português**. Identificadores em inglês.
- Números de balanceamento (custos, produção, consumo, thresholds, escala de tempo) **nunca ficam hardcoded**: vão para ScriptableObjects em `Assets/Data` ou para a classe de configuração do sistema, alimentada pela planilha.
- Eventos entre sistemas via `event Action<...>` em C#; nada de `FindObjectOfType` em `Update`.
- Sem pacotes de terceiros sem combinar (nada de DOTween, Odin etc.).

## Testes

Unity Test Framework, EditMode, NUnit. Um arquivo de teste por classe pura: `GameClockTests.cs`. Rodar em batch:

```
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults.xml -logFile -
```

Smoke test da demo (PlayMode, `DemoSmokeTests`): monta a cena com `DemoBootstrap`, simula 5 dias e constrói. Rodar antes de entregar uma build:

```
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults PlayMode.xml -logFile -
```

Se o Unity não estiver instalado na máquina, dizer isso no PR em vez de afirmar que os testes passaram.

## Blender

Tudo em `tools/blender`, rodando sem interface: `blender -b --python tools/blender/render_sprites.py -- <args>`. Câmera ortográfica isométrica, **4 direções** (N, E, S, W), fundo transparente, PNG por direção + spritesheet horizontal. Sprites vão para `Assets/Sprites/<Categoria>/<Nome>/`.

## Decisões já tomadas (atualizar quando mudar)

- 2026-12-02: para reduzir a espera (brainstorming com o Otávio): uma vaga de pesquisa por Laboratório (SCRUM-209); população cresce 2 por dia e a obra entrega mais por dia (SCRUM-210); objetivos em `Objetivos.csv` e eventos em `Eventos.csv` (SCRUM-211); a cidade começa numa cúpula 12x12 e compra terras em `Terras.csv` (SCRUM-212). O tutorial precisa cobrir todo sistema novo (pedido do Otávio, SCRUM-213).
- 2026-12-02: a obra do Monumento só usa o estoque acima de uma **reserva** de `monumentReserveDays` dias de consumo (Tempo.csv, valor 1); a contagem de colapso continua por viradas de dia (SCRUM-203). Detalhes em `docs/correcoes-2026-12-02.md`.
- 2026-12-02: a **introdução** também toca em toda partida nova (SCRUM-205). Música de teste gerada por `tools/audio/make_music.py` (SCRUM-206).
- 2026-12-02: o tutorial aparece em **toda partida nova** (não só na primeira); pode ser pulado e não aparece em save carregado (SCRUM-202).
- 2026-11-04: **4 direções** confirmado (SCRUM-115). Escala de tempo **60 s por dia, 24 ticks** (SCRUM-119). Início: 5 habitantes, 100/100/80, Moradia + Gerador + Planta de O2 + Fazenda (SCRUM-120). Colapso com **3 dias** sem energia ou oxigênio (SCRUM-121). Tudo em `docs/balanceamento/*.csv`.
- 2026-11-04: `.meta` de `Assets/` são versionados; sempre commitar junto com o arquivo.
- 2026-11-04: planilha de balanceamento = CSVs em `docs/balanceamento`; `Assets/Data` é gerado por **Drowned → Gerar dados da planilha** e também versionado.
- 2026-10-30: raiz do repositório é a raiz do projeto Unity.
- 2026-10-30: planilha de balanceamento é a fonte única dos números; ScriptableObjects são gerados a partir dela.
