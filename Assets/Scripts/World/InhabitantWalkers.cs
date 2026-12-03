using System.Collections.Generic;
using System.Linq;
using Drowned.Core;
using UnityEngine;

namespace Drowned.World
{
    /// <summary>
    /// Habitantes andando pelo mapa (SCRUM-126/139): um mergulhador por habitante, até <see cref="_maxWalkers"/>,
    /// circulando entre as estruturas pelas células livres, contornando as construções (rota em grade, SCRUM-199). Cada um tem um tom de roupa diferente (variações da SCRUM-139) e vira para a
    /// direção em que anda usando as 4 direções do sheet. Andam no tempo do jogo: param na pausa e aceleram em 2x/3x.
    /// Sprites de <c>Resources/Characters/Inhabitant/Inhabitant_sheet</c>; sem eles, não desenha nada.
    /// Especialistas desbloqueados (SCRUM-152) aparecem nos primeiros mergulhadores com o sprite próprio
    /// (<c>Characters/Specialist_&lt;id&gt;</c>), sem tinta de roupa; sem o sprite, ficam com o visual comum.
    /// Com a obra do Monumento ligada (SCRUM-208), parte deles vai para a borda do Monumento e fica trabalhando:
    /// soltam faíscas enquanto a obra recebe recursos e comemoram quando uma etapa termina.
    /// </summary>
    public sealed class InhabitantWalkers : MonoBehaviour
    {
        [SerializeField] private string _sheetPath = "Characters/Inhabitant/Inhabitant_sheet";
        [Tooltip("Caminho em Resources do sheet de cada especialista; {0} é o id (engineer, biologist...).")]
        [SerializeField] private string _specialistSheetFormat = "Characters/Specialist_{0}/Specialist_{0}_sheet";
        [SerializeField, Range(0, 100)] private int _maxWalkers = 24;
        [SerializeField, Min(0.05f)] private float _speed = 0.55f;
        [Tooltip("Raio, em células, em volta de uma estrutura onde o habitante escolhe o próximo destino.")]
        [SerializeField, Min(1)] private int _wanderRadius = 3;
        [SerializeField] private Vector2 _pauseAtTarget = new Vector2(0.5f, 2.5f);
        [SerializeField] private Color[] _suitTints =
        {
            Color.white,
            new Color(0.75f, 0.9f, 1f),
            new Color(1f, 0.85f, 0.7f),
            new Color(0.8f, 1f, 0.8f),
            new Color(1f, 0.8f, 0.9f),
            new Color(0.85f, 0.8f, 1f),
        };

        [Header("Obra do Monumento (SCRUM-208)")]
        [SerializeField, Range(0, 12)] private int _maxWorkers = 6;
        [SerializeField] private Vector2 _sparkInterval = new Vector2(0.25f, 0.7f);
        [SerializeField] private Color _sparkColor = new Color(1f, 0.82f, 0.35f, 1f);
        [SerializeField, Min(0f)] private float _celebrateSeconds = 3f;

        private const float Scale = 1f;

        private GameManager _game;
        private TilemapMapBehaviour _map;
        private Sprite[] _facing; // S, W, N, E
        private readonly Dictionary<string, Sprite[]> _specialistFacing = new Dictionary<string, Sprite[]>();
        private int _appliedSpecialists = -1;
        private readonly List<Walker> _walkers = new List<Walker>();
        private System.Random _rng = new System.Random(11);

        // Pegada do Monumento no grid; sem ela ninguém trabalha
        private bool _hasSite;
        private int _siteX, _siteY, _siteSize;
        private Vector3 _siteCenter;
        private float _celebrateUntil;
        private readonly List<(Transform t, SpriteRenderer r, float born, float life, Vector3 velocity)> _sparks =
            new List<(Transform, SpriteRenderer, float, float, Vector3)>();
        private static Sprite _sparkSprite;

        private sealed class Walker
        {
            public SpriteRenderer Renderer;
            public Sprite[] Sheet;
            public Color Tint;
            public Vector3 Position;
            /// <summary>Próximos pontos a percorrer (centros de célula livres), até o destino.</summary>
            public readonly Queue<Vector3> Path = new Queue<Vector3>();
            /// <summary>Rota precisa ser refeita (estrutura nova pode ter bloqueado o caminho).</summary>
            public bool Replan;
            public float WaitUntil;
            public int Facing;
            public float Phase;
            /// <summary>Escalado para a obra do Monumento.</summary>
            public bool Worker;
            /// <summary>Já chegou ao posto na borda do Monumento.</summary>
            public bool AtWork;
            public float NextSpark;
        }

        public void Configure(TilemapMapBehaviour map)
        {
            _map = map;
        }

        /// <summary>Diz onde fica o Monumento no grid (âncora e lado), para os trabalhadores da obra. Chame antes do Start.</summary>
        public void ConfigureWorkSite(int x, int y, int size)
        {
            _hasSite = size > 0;
            _siteX = x;
            _siteY = y;
            _siteSize = size;
        }

        private void Start()
        {
            var gm = GameManagerBehaviour.Instance;
            _game = gm != null ? gm.Game : null;
            if (_game == null || _map == null) { enabled = false; return; }

            _facing = LoadFacing(_sheetPath);
            if (_facing == null)
            {
                Debug.Log($"InhabitantWalkers: sheet Resources/{_sheetPath} não encontrado; habitantes não serão desenhados.", this);
                enabled = false;
                return;
            }
            _game.Population.OnPopulationChanged += HandlePopulationChanged;
            _game.Structures.OnStructureBuilt += HandleStructureBuilt;
            _game.Monument.OnStageCompleted += HandleStageCompleted;
            if (_hasSite)
                _siteCenter = (_map.GridToWorldCenter(_siteX, _siteY) + _map.GridToWorldCenter(_siteX + _siteSize - 1, _siteY + _siteSize - 1)) * 0.5f;
            Sync();
        }

        private void HandleStageCompleted(int _) => _celebrateUntil = Time.time + _celebrateSeconds;

        private void OnDestroy()
        {
            if (_game == null) return;
            _game.Population.OnPopulationChanged -= HandlePopulationChanged;
            _game.Structures.OnStructureBuilt -= HandleStructureBuilt;
            _game.Monument.OnStageCompleted -= HandleStageCompleted;
            foreach (var s in _sparks)
                if (s.t != null) Destroy(s.t.gameObject);
            _sparks.Clear();
        }

        private void HandlePopulationChanged(int _) => Sync();

        // Construção nova pode cair no caminho ou em cima de alguém: todos refazem a rota (SCRUM-199)
        private void HandleStructureBuilt(StructureInstance _)
        {
            foreach (var w in _walkers) w.Replan = true;
        }

        private Sprite[] LoadFacing(string path)
        {
            var all = UnityEngine.Resources.LoadAll<Sprite>(path);
            if (all == null || all.Length == 0) return null;
            var result = new Sprite[4];
            string[] dirs = { "S", "W", "N", "E" };
            for (int i = 0; i < dirs.Length; i++)
                result[i] = all.FirstOrDefault(s => s.name.EndsWith("_" + dirs[i] + "_000")) ?? all[0];
            return result;
        }

        /// <summary>Cria ou remove mergulhadores até bater com a população.</summary>
        private void Sync()
        {
            int wanted = InhabitantMath.WalkerCount(_game.Population.Population, _maxWalkers);
            while (_walkers.Count < wanted) _walkers.Add(Spawn(_walkers.Count));
            while (_walkers.Count > wanted)
            {
                var w = _walkers[_walkers.Count - 1];
                if (w.Renderer != null) Destroy(w.Renderer.gameObject);
                _walkers.RemoveAt(_walkers.Count - 1);
            }
            ApplyAppearance();
        }

        /// <summary>Os primeiros mergulhadores viram os especialistas desbloqueados; o resto usa o visual comum.</summary>
        private void ApplyAppearance()
        {
            var unlocked = _game.Specialists.Unlocked;
            _appliedSpecialists = unlocked.Count;
            for (int i = 0; i < _walkers.Count; i++)
            {
                var w = _walkers[i];
                int slot = InhabitantMath.SpecialistSlot(i, unlocked.Count, _walkers.Count);
                Sprite[] sheet = slot >= 0 ? SpecialistFacing(unlocked[slot].Id) : null;
                w.Sheet = sheet ?? _facing;
                w.Renderer.color = sheet != null ? Color.white : w.Tint;
            }
        }

        private Sprite[] SpecialistFacing(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!_specialistFacing.TryGetValue(id, out var sheet))
            {
                sheet = LoadFacing(string.Format(_specialistSheetFormat, id));
                _specialistFacing[id] = sheet; // guarda null também, para não procurar de novo
            }
            return sheet;
        }

        private Walker Spawn(int index)
        {
            var go = new GameObject("Inhabitant" + index);
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(Scale, Scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = _facing[InhabitantMath.FacingDownLeft];
            BlobShadow.Attach(go.transform, 0.3f, 0.4f);
            var tint = _suitTints.Length > 0 ? _suitTints[index % _suitTints.Length] : Color.white;
            r.color = tint;
            var walker = new Walker
            {
                Renderer = r,
                Sheet = _facing,
                Tint = tint,
                Position = RandomCell(out var cell) ? Jitter(_map.GridToWorldCenter(cell.x, cell.y)) : CenterOfMap(),
                WaitUntil = 0f,
                Facing = InhabitantMath.FacingDownLeft,
                Phase = (float)_rng.NextDouble(),
            };
            PlanNewTrip(walker);
            return walker;
        }

        /// <summary>Uma célula livre perto de uma estrutura qualquer (ou do centro do mapa, se não houver).</summary>
        private bool RandomCell(out (int x, int y) cell)
        {
            var grid = _map.Map;
            var structures = _game.Structures.Instances.ToList();
            int cx = grid.Width / 2, cy = grid.Height / 2;
            if (structures.Count > 0)
            {
                var s = structures[_rng.Next(structures.Count)];
                cx = s.X;
                cy = s.Y;
            }
            for (int tries = 0; tries < 12; tries++)
            {
                int x = cx + _rng.Next(-_wanderRadius, _wanderRadius + 1);
                int y = cy + _rng.Next(-_wanderRadius, _wanderRadius + 1);
                if (InhabitantMath.IsWalkable(grid, x, y))
                {
                    cell = (x, y);
                    return true;
                }
            }
            cell = default;
            return false;
        }

        /// <summary>
        /// Último recurso quando o sorteio não acha célula livre: a célula andável mais próxima do centro do mapa.
        /// O centro em si fica dentro do Monumento, e quem nascia ali nunca achava rota para sair (SCRUM-203).
        /// </summary>
        private Vector3 CenterOfMap()
        {
            var grid = _map.Map;
            int cx = grid.Width / 2, cy = grid.Height / 2;
            int reach = Mathf.Max(grid.Width, grid.Height);
            for (int r = 0; r <= reach; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue; // só o anel de raio r
                        if (InhabitantMath.IsWalkable(grid, cx + dx, cy + dy)) return _map.GridToWorldCenter(cx + dx, cy + dy);
                    }
            return _map.GridToWorldCenter(cx, cy);
        }

        /// <summary>Espalha dentro da célula para não andarem todos em fila no centro.</summary>
        private Vector3 Jitter(Vector3 c) =>
            c + new Vector3(((float)_rng.NextDouble() - 0.5f) * 0.3f, ((float)_rng.NextDouble() - 0.5f) * 0.15f, 0f);

        /// <summary>Escolhe um destino e monta a rota pelas células livres. Sem rota, tenta outro destino.</summary>
        private void PlanNewTrip(Walker w)
        {
            w.Path.Clear();
            w.Replan = false;
            w.AtWork = false;
            var here = _map.WorldToGrid(w.Position);
            if (w.Worker && TryGoToWork(w, here)) return;
            for (int tries = 0; tries < 4; tries++)
            {
                if (!RandomCell(out var target)) continue;
                if (TryRoute(w, here, target)) return;
            }
        }

        /// <summary>Manda o trabalhador para um posto livre na borda do Monumento. Falso se não há posto alcançável.</summary>
        private bool TryGoToWork(Walker w, Vector2Int here)
        {
            var posts = InhabitantMath.RingCells(_map.Map, _siteX, _siteY, _siteSize, _siteSize);
            if (posts.Count == 0) return false;
            if (posts.Contains((here.x, here.y)))
            {
                w.AtWork = true;
                return true;
            }
            for (int tries = 0; tries < 4; tries++)
                if (TryRoute(w, here, posts[_rng.Next(posts.Count)])) return true;
            return false;
        }

        /// <summary>Escala ou dispensa trabalhadores conforme a obra: os últimos da lista (os primeiros são os especialistas).</summary>
        private void UpdateWorkers()
        {
            bool active = _hasSite && !_game.IsOver && _game.Monument.IsActive;
            int wanted = InhabitantMath.WorkerCount(_walkers.Count, active, _maxWorkers);
            for (int i = 0; i < _walkers.Count; i++)
            {
                var w = _walkers[i];
                bool worker = i >= _walkers.Count - wanted;
                if (w.Worker == worker) continue;
                w.Worker = worker;
                w.AtWork = false;
                w.Path.Clear();
                w.WaitUntil = 0f; // sai na hora, para o posto ou de volta para a cidade
            }
        }

        private void SpawnSpark(Walker w)
        {
            if (_sparkSprite == null) _sparkSprite = MakeSparkSprite();
            var go = new GameObject("Spark");
            go.transform.SetParent(transform, false);
            Vector3 toSite = (_siteCenter - w.Position).normalized;
            go.transform.position = w.Position + toSite * 0.22f + new Vector3(0f, 0.3f, 0f);
            float size = Mathf.Lerp(0.05f, 0.1f, (float)_rng.NextDouble());
            go.transform.localScale = new Vector3(size, size, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = _sparkSprite;
            r.color = _sparkColor;
            r.sortingOrder = w.Renderer.sortingOrder + 1;
            var velocity = new Vector3(((float)_rng.NextDouble() - 0.5f) * 0.9f, 0.5f + (float)_rng.NextDouble() * 0.6f, 0f);
            _sparks.Add((go.transform, r, Time.time, Mathf.Lerp(0.35f, 0.6f, (float)_rng.NextDouble()), velocity));
        }

        private void UpdateSparks(float now)
        {
            float dt = Time.deltaTime;
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var s = _sparks[i];
                float age = (now - s.born) / s.life;
                if (s.t == null || age >= 1f)
                {
                    if (s.t != null) Destroy(s.t.gameObject);
                    _sparks.RemoveAt(i);
                    continue;
                }
                s.velocity += new Vector3(0f, -1.8f * dt, 0f); // caem um pouco, como faísca de solda
                s.t.position += s.velocity * dt;
                _sparks[i] = s;
                var c = _sparkColor;
                c.a *= 1f - age;
                s.r.color = c;
            }
        }

        private static Sprite MakeSparkSprite()
        {
            const int size = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            float c = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d * d)));
                }
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        /// <summary>Refaz a rota até o mesmo destino final; se não der mais, escolhe outro.</summary>
        private void Replan(Walker w)
        {
            w.Replan = false;
            if (w.Path.Count == 0)
            {
                // Parado: só precisa sair se construíram em cima dele
                var cell = _map.WorldToGrid(w.Position);
                if (!InhabitantMath.IsWalkable(_map.Map, cell.x, cell.y)) PlanNewTrip(w);
                return;
            }
            Vector3 last = w.Path.ToArray()[w.Path.Count - 1];
            var target = _map.WorldToGrid(last);
            var here = _map.WorldToGrid(w.Position);
            w.Path.Clear();
            if (!TryRoute(w, here, (target.x, target.y))) PlanNewTrip(w);
        }

        private bool TryRoute(Walker w, Vector2Int here, (int x, int y) target)
        {
            var path = InhabitantMath.FindPath(_map.Map, here.x, here.y, target.x, target.y);
            if (path == null || path.Count == 0) return false;
            for (int i = 0; i < path.Count; i++)
            {
                var c = _map.GridToWorldCenter(path[i].x, path[i].y);
                // Só o ponto final ganha deslocamento; os do meio ficam no centro da célula, longe das paredes
                w.Path.Enqueue(i == path.Count - 1 ? Jitter(c) : c);
            }
            return true;
        }

        private void Update()
        {
            if (_game == null) return;
            // Desbloqueio durante a partida ou vindo de um save (Restore não dispara evento)
            if (_game.Specialists.UnlockedCount != _appliedSpecialists) ApplyAppearance();
            float mult = _game.IsOver ? 0f : _game.Clock.Speed.Multiplier();
            float dt = Time.deltaTime * mult;
            float now = Time.time;
            UpdateWorkers();
            bool building = _hasSite && !_game.Monument.DrainPerDay.IsZero; // a obra está de fato recebendo recursos
            bool celebrating = now < _celebrateUntil;

            foreach (var w in _walkers)
            {
                if (w.Renderer == null) continue;
                if (w.Replan) Replan(w);
                bool moving = false;
                if (dt > 0f && now >= w.WaitUntil)
                {
                    if (w.Path.Count == 0)
                    {
                        // Quem está no posto fica; os outros escolhem a próxima volta
                        if (!(w.Worker && w.AtWork)) PlanNewTrip(w);
                    }
                    else
                    {
                        Vector3 next = w.Path.Peek();
                        Vector3 delta = next - w.Position;
                        float dist = delta.magnitude;
                        float step = _speed * dt;
                        if (dist <= step)
                        {
                            w.Position = next;
                            w.Path.Dequeue();
                            // Chegou ao destino final: o trabalhador assume o posto; os outros descansam um pouco
                            if (w.Path.Count == 0)
                            {
                                if (w.Worker) w.AtWork = true;
                                else w.WaitUntil = now + Mathf.Lerp(_pauseAtTarget.x, _pauseAtTarget.y, (float)_rng.NextDouble()) / Mathf.Max(1f, mult);
                            }
                        }
                        else
                        {
                            w.Position += delta / dist * step;
                            moving = true;
                        }
                        w.Facing = InhabitantMath.DirectionIndex(delta.x, delta.y, w.Facing);
                    }
                }

                float bob = moving ? InhabitantMath.StepBob(now * mult, w.Phase, 2.2f, 0.035f) : 0f;
                if (w.Worker && w.AtWork && !moving)
                {
                    Vector3 toSite = _siteCenter - w.Position;
                    w.Facing = InhabitantMath.DirectionIndex(toSite.x, toSite.y, w.Facing);
                    if (celebrating) bob = Mathf.Abs(Mathf.Sin((now + w.Phase) * 9f)) * 0.16f;       // pulinhos
                    else if (building && dt > 0f)
                    {
                        bob = InhabitantMath.StepBob(now * mult, w.Phase, 3.2f, 0.05f);              // martelando
                        if (now >= w.NextSpark)
                        {
                            SpawnSpark(w);
                            w.NextSpark = now + Mathf.Lerp(_sparkInterval.x, _sparkInterval.y, (float)_rng.NextDouble()) / Mathf.Max(1f, mult);
                        }
                    }
                }
                w.Renderer.transform.position = w.Position + new Vector3(0f, bob, 0f);
                w.Renderer.sprite = (w.Sheet ?? _facing)[w.Facing];
                var cell = _map.WorldToGrid(w.Position);
                w.Renderer.sortingOrder = StructureManagerBehaviour.WalkerSortingOrderFor(cell.x, cell.y);
            }
            UpdateSparks(now);
        }
    }
}
