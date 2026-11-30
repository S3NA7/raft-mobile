using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// Combina as peças estáticas da construção 3D (pilares, pisos, paredes, escadas, telhados...)
    /// em malhas filhas da jangada, separadas por setor de 4×4 células, por andar e por material.
    /// <para>
    /// - Lê as malhas de origem uma única vez (molde em cache) e copia os vértices com a pose de
    ///   <see cref="LogicaConstrucao3D.Centro"/> e a cor de vértice de <see cref="PaletaPintura"/>.
    /// - Não deixa objetos de desenho por peça: apenas colisores (criados por quem integra) e a
    ///   folha da porta (<see cref="PortaConstruida"/>) ficam separados.
    /// - <see cref="Registrar"/>, <see cref="Remover"/> e <see cref="Repintar"/> só marcam o setor
    ///   como sujo; o <see cref="LateUpdate"/> refaz no máximo 1 setor por quadro.
    /// - Quadros sem alteração têm custo quase zero e 0 alocação.
    /// - Reaproveita listas e <see cref="Mesh"/> (<c>Clear</c> + <c>SetVertices</c>...), usando
    ///   índices de 32 bits somente acima de 65 mil vértices.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(92)]
    public sealed class CombinadorConstrucao3D : MonoBehaviour
    {
        public const int TamanhoSetor = 4;
        private const int LimiteVertices16Bits = 65000;
        private static readonly int IdUsarNormal = Shader.PropertyToID("_UsarNormal");
        private static readonly Color32 Branco = new Color32(255, 255, 255, 255);

        private readonly struct ChaveSetor : IEquatable<ChaveSetor>
        {
            public readonly int x;
            public readonly int andar;
            public readonly int z;

            public ChaveSetor(int x, int andar, int z)
            {
                this.x = x;
                this.andar = andar;
                this.z = z;
            }

            public bool Equals(ChaveSetor outro) => x == outro.x && andar == outro.andar && z == outro.z;
            public override bool Equals(object obj) => obj is ChaveSetor outro && Equals(outro);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = x;
                    h = (h * 397) ^ andar;
                    h = (h * 397) ^ z;
                    return h;
                }
            }
        }

        private readonly struct ChaveLote : IEquatable<ChaveLote>
        {
            public readonly Material material;
            public readonly ShadowCastingMode sombras;
            public readonly bool recebeSombras;
            public readonly int camada;
            public readonly bool usaTangentes;

            public ChaveLote(Material material, ShadowCastingMode sombras, bool recebeSombras,
                int camada, bool usaTangentes)
            {
                this.material = material;
                this.sombras = sombras;
                this.recebeSombras = recebeSombras;
                this.camada = camada;
                this.usaTangentes = usaTangentes;
            }

            public bool Equals(ChaveLote outro)
            {
                return ReferenceEquals(material, outro.material)
                    && sombras == outro.sombras
                    && recebeSombras == outro.recebeSombras
                    && camada == outro.camada
                    && usaTangentes == outro.usaTangentes;
            }

            public override bool Equals(object obj) => obj is ChaveLote outro && Equals(outro);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = material != null ? material.GetInstanceID() : 0;
                    h = (h * 397) ^ (int)sombras;
                    h = (h * 397) ^ (recebeSombras ? 1 : 0);
                    h = (h * 397) ^ camada;
                    h = (h * 397) ^ (usaTangentes ? 2 : 0);
                    return h;
                }
            }
        }

        private sealed class ParteMolde
        {
            public ChaveLote chave;
            public Vector3[] vertices;
            public Vector3[] normais;
            public Vector4[] tangentes;
            public Vector2[] uvs;
            public Color32[] cores;
            public int[] indices;
        }

        private sealed class MoldePeca
        {
            public ParteMolde[] partes;
        }

        private sealed class RegistroPeca
        {
            public PecaConstruida peca;
            public ChaveSetor setor;
        }

        private sealed class LoteSetor
        {
            public GameObject objeto;
            public MeshFilter filtro;
            public MeshRenderer renderer;
            public Mesh malha;
            public int vertices;
            public int triangulos;
        }

        private sealed class Setor
        {
            public ChaveSetor chave;
            public bool sujo;
            public readonly List<PecaConstruida> pecas = new List<PecaConstruida>();
            public readonly List<LoteSetor> lotes = new List<LoteSetor>();
        }

        private sealed class AcumuladorLote
        {
            public ChaveLote chave;
            public bool temCoresNaoBrancas;
            public readonly List<Vector3> vertices = new List<Vector3>(256);
            public readonly List<Vector3> normais = new List<Vector3>(256);
            public readonly List<Vector4> tangentes = new List<Vector4>(256);
            public readonly List<Vector2> uvs = new List<Vector2>(256);
            public readonly List<Color32> cores = new List<Color32>(256);
            public readonly List<int> indices = new List<int>(512);

            public void Limpar()
            {
                temCoresNaoBrancas = false;
                vertices.Clear();
                normais.Clear();
                tangentes.Clear();
                uvs.Clear();
                cores.Clear();
                indices.Clear();
            }
        }

        private static readonly Dictionary<string, MoldePeca> cacheMoldesPrefabs =
            new Dictionary<string, MoldePeca>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MoldePeca> cacheMoldesCaixas =
            new Dictionary<string, MoldePeca>(StringComparer.Ordinal);
        private static readonly HashSet<Mesh> malhasAvisadas = new HashSet<Mesh>();

        private readonly Dictionary<ChaveSetor, Setor> setores = new Dictionary<ChaveSetor, Setor>();
        private readonly Dictionary<int, RegistroPeca> pecasPorId = new Dictionary<int, RegistroPeca>();
        private readonly List<Setor> setoresSujos = new List<Setor>();

        private readonly Dictionary<ChaveLote, AcumuladorLote> gruposTemp = new Dictionary<ChaveLote, AcumuladorLote>();
        private readonly List<AcumuladorLote> gruposAtivosTemp = new List<AcumuladorLote>();
        private readonly Stack<AcumuladorLote> poolAcumuladores = new Stack<AcumuladorLote>();

        private Transform conteiner;
        private bool usarCaixasSimples;

        public int Setores { get; private set; }
        public int Triangulos { get; private set; }
        public int Chamadas { get; private set; }
        public int SetoresSujos => setoresSujos.Count;

        /// <summary>Quando verdadeiro, lê os modelos de reserva (caixas simples) em vez de prefabs. Útil para testes.</summary>
        public bool UsarCaixasSimples
        {
            get => usarCaixasSimples;
            set => usarCaixasSimples = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void LimparCacheMoldes()
        {
            cacheMoldesPrefabs.Clear();
            cacheMoldesCaixas.Clear();
            malhasAvisadas.Clear();
        }

        /// <summary>
        /// Setor de uma peça (4×4 células por andar). A grade é centrada no começo da jangada (divisas em −6, −2, 2 e 6),
        /// então a jangada 12×12 cabe em 3 colunas. O que conta é onde a peça fica: a parede de fora do lado negativo é
        /// guardada na célula vizinha (−7), e pela célula ela criaria uma 4ª coluna sozinha. Bem na divisa, vai para o
        /// lado do centro. O telhado do topo fica no setor do último andar.
        /// </summary>
        public static Vector3Int SetorDe(string tipo, int x, int andar, int z, int lado)
        {
            float cx = x + 0.5f, cz = z + 0.5f;
            if (TiposPeca.EhBorda(tipo) || tipo == TiposPeca.Pilar)
            {
                if (lado == 0 || lado == 2) cz += 0.5f;
                if (lado == 1 || lado == 2) cx += 0.5f;
            }
            return new Vector3Int(Coluna(cx), Mathf.Min(andar, MedidasJangada.MaximoAndares - 1), Coluna(cz));
        }

        private static int Coluna(float coordenada)
        {
            coordenada += coordenada > 0f ? -0.01f : 0.01f; // na divisa, para o lado do centro
            return Mathf.FloorToInt((coordenada + TamanhoSetor * 0.5f) / TamanhoSetor);
        }

        /// <summary>Registra (ou atualiza) uma peça e marca seu setor como sujo para reconstrução.</summary>
        public void Registrar(PecaConstruida p)
        {
            if (p == null) return;

            ChaveSetor chave = ChaveDe(p);
            if (pecasPorId.TryGetValue(p.id, out RegistroPeca existente))
            {
                if (setores.TryGetValue(existente.setor, out Setor setorAntigo))
                {
                    setorAntigo.pecas.Remove(existente.peca);
                    MarcarSujo(setorAntigo);
                }
                existente.peca = p;
                existente.setor = chave;
            }
            else
            {
                pecasPorId[p.id] = new RegistroPeca { peca = p, setor = chave };
            }

            Setor setor = ObterOuCriarSetor(chave);
            setor.pecas.Add(p);
            MarcarSujo(setor);
        }

        /// <summary>Remove uma peça pelo id e marca seu setor como sujo.</summary>
        public void Remover(int id)
        {
            if (!pecasPorId.TryGetValue(id, out RegistroPeca registro)) return;
            pecasPorId.Remove(id);

            if (setores.TryGetValue(registro.setor, out Setor setor))
            {
                setor.pecas.Remove(registro.peca);
                MarcarSujo(setor);
            }
        }

        /// <summary>Marca o setor da peça como sujo para aplicar a cor atual de <see cref="PecaConstruida.cor"/>.</summary>
        public void Repintar(int id)
        {
            if (!pecasPorId.TryGetValue(id, out RegistroPeca registro)) return;
            if (setores.TryGetValue(registro.setor, out Setor setor))
            {
                MarcarSujo(setor);
            }
        }

        /// <summary>Destrói todas as malhas e lotes criados e limpa todos os registros.</summary>
        public void LimparTudo()
        {
            foreach (KeyValuePair<ChaveSetor, Setor> par in setores)
            {
                Setor setor = par.Value;
                for (int i = 0; i < setor.lotes.Count; i++)
                {
                    DestruirLote(setor.lotes[i]);
                }
                setor.lotes.Clear();
                setor.pecas.Clear();
                setor.sujo = false;
            }

            if (conteiner != null)
            {
                DestruirObjeto(conteiner.gameObject);
                conteiner = null;
            }

            setores.Clear();
            pecasPorId.Clear();
            setoresSujos.Clear();
            DevolverAcumuladores();
            Setores = 0;
            Triangulos = 0;
            Chamadas = 0;
        }

        /// <summary>Refaz imediatamente todos os setores sujos (carregamento de save e provas).</summary>
        public void RefazerAgora()
        {
            while (setoresSujos.Count > 0)
            {
                ProcessarProximoSetorSujoInterno();
            }
            AtualizarEstatisticas();
        }

        /// <summary>
        /// Refaz no máximo 1 setor sujo e atualiza as estatísticas.
        /// Chamado pelo <see cref="LateUpdate"/> e exposto para testes em EditMode.
        /// </summary>
        public bool ProcessarProximoSetorSujo()
        {
            if (setoresSujos.Count == 0) return false;
            ProcessarProximoSetorSujoInterno();
            AtualizarEstatisticas();
            return true;
        }

        /// <summary>Preenche <paramref name="destino"/> com as malhas atualmente ativas nos setores.</summary>
        public void ColetarMalhasAtivas(List<Mesh> destino)
        {
            if (destino == null) return;
            destino.Clear();
            foreach (KeyValuePair<ChaveSetor, Setor> par in setores)
            {
                List<LoteSetor> lotes = par.Value.lotes;
                for (int i = 0; i < lotes.Count; i++)
                {
                    LoteSetor lote = lotes[i];
                    if (lote.objeto != null && lote.objeto.activeSelf && lote.renderer != null &&
                        lote.renderer.enabled && lote.malha != null && lote.vertices > 0)
                    {
                        destino.Add(lote.malha);
                    }
                }
            }
        }

        /// <summary>Soma dos vértices desenhados em todos os setores ativos.</summary>
        public int ContarVerticesAtivos()
        {
            int total = 0;
            foreach (KeyValuePair<ChaveSetor, Setor> par in setores)
            {
                List<LoteSetor> lotes = par.Value.lotes;
                for (int i = 0; i < lotes.Count; i++)
                {
                    LoteSetor lote = lotes[i];
                    if (lote.objeto != null && lote.objeto.activeSelf && lote.renderer != null && lote.renderer.enabled)
                    {
                        total += lote.vertices;
                    }
                }
            }
            return total;
        }

        private void OnEnable()
        {
            if (conteiner != null) conteiner.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (conteiner != null) conteiner.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            LimparTudo();
        }

        private void LateUpdate()
        {
            if (setoresSujos.Count == 0) return;
            ProcessarProximoSetorSujo();
        }

        private void ProcessarProximoSetorSujoInterno()
        {
            int ultimo = setoresSujos.Count - 1;
            Setor setor = setoresSujos[ultimo];
            setoresSujos.RemoveAt(ultimo);
            if (setor.sujo) RefazerSetor(setor);
        }

        private Setor ObterOuCriarSetor(ChaveSetor chave)
        {
            if (!setores.TryGetValue(chave, out Setor setor))
            {
                setor = new Setor { chave = chave };
                setores[chave] = setor;
            }
            return setor;
        }

        private void MarcarSujo(Setor setor)
        {
            if (setor.sujo) return;
            setor.sujo = true;
            setoresSujos.Add(setor);
        }

        private void RefazerSetor(Setor setor)
        {
            setor.sujo = false;

            if (setor.pecas.Count == 0)
            {
                for (int i = 0; i < setor.lotes.Count; i++) DesligarLote(setor.lotes[i]);
                return;
            }

            DevolverAcumuladores();

            for (int p = 0; p < setor.pecas.Count; p++)
            {
                PecaConstruida peca = setor.pecas[p];
                MoldePeca molde = ObterMolde(peca.tipo);
                if (molde == null || molde.partes.Length == 0) continue;

                var lugar = new LugarPeca(peca.tipo, peca.x, peca.andar, peca.z, peca.lado, peca.giro);
                LogicaConstrucao3D.Centro(in lugar, out Vector3 posicaoLocal, out float giroGraus);

                float rad = giroGraus * Mathf.Deg2Rad;
                float sen = Mathf.Sin(rad);
                float cos = Mathf.Cos(rad);
                Color32 tinta = PaletaPintura.CorParaVertice(peca.cor);
                bool pintar = peca.cor != 0;

                ParteMolde[] partes = molde.partes;
                for (int m = 0; m < partes.Length; m++)
                {
                    ParteMolde parte = partes[m];
                    AcumuladorLote acc = ObterOuCriarAcumulador(parte.chave);
                    AdicionarParte(acc, parte, posicaoLocal, sen, cos, tinta, pintar);
                }
            }

            GarantirConteiner();

            int indiceLote = 0;
            for (int g = 0; g < gruposAtivosTemp.Count; g++)
            {
                AcumuladorLote acc = gruposAtivosTemp[g];
                if (acc.vertices.Count == 0 || acc.indices.Count == 0) continue;

                LoteSetor lote = ObterOuCriarLote(setor, indiceLote);
                Mesh malha = lote.malha;
                if (malha == null)
                {
                    malha = new Mesh
                    {
                        name = $"Malha3D_{setor.chave.x}_{setor.chave.andar}_{setor.chave.z}_{indiceLote}",
                    };
                    lote.malha = malha;
                }

                malha.Clear(false);
                malha.indexFormat = acc.vertices.Count > LimiteVertices16Bits
                    ? IndexFormat.UInt32
                    : IndexFormat.UInt16;
                malha.SetVertices(acc.vertices);
                malha.SetNormals(acc.normais);
                malha.SetUVs(0, acc.uvs);
                malha.SetColors(acc.cores);
                if (acc.chave.usaTangentes) malha.SetTangents(acc.tangentes);
                malha.SetTriangles(acc.indices, 0, true);

                lote.filtro.sharedMesh = malha;
                lote.renderer.sharedMaterial = acc.chave.material;
                lote.renderer.shadowCastingMode = acc.chave.sombras;
                lote.renderer.receiveShadows = acc.chave.recebeSombras;
                lote.renderer.enabled = true;
                lote.objeto.layer = acc.chave.camada != 0 ? acc.chave.camada : gameObject.layer;
                lote.objeto.SetActive(true);
                lote.vertices = acc.vertices.Count;
                lote.triangulos = acc.indices.Count / 3;
                indiceLote++;
            }

            for (int i = indiceLote; i < setor.lotes.Count; i++)
            {
                DesligarLote(setor.lotes[i]);
            }

            DevolverAcumuladores();
        }

        private static void AdicionarParte(AcumuladorLote acc, ParteMolde parte, Vector3 pos,
            float sen, float cos, Color32 tinta, bool pintar)
        {
            Vector3[] srcVerts = parte.vertices;
            Vector3[] srcNorms = parte.normais;
            Vector2[] srcUvs = parte.uvs;
            Color32[] srcCores = parte.cores;
            Vector4[] srcTangs = parte.tangentes;
            int[] srcIndices = parte.indices;

            int qtdVerts = srcVerts.Length;
            int baseVertice = acc.vertices.Count;
            float px = pos.x;
            float py = pos.y;
            float pz = pos.z;

            List<Vector3> dstVerts = acc.vertices;
            List<Vector3> dstNorms = acc.normais;
            List<Vector2> dstUvs = acc.uvs;
            List<Color32> dstCores = acc.cores;

            for (int i = 0; i < qtdVerts; i++)
            {
                Vector3 v = srcVerts[i];
                dstVerts.Add(new Vector3(v.x * cos + v.z * sen + px, v.y + py, -v.x * sen + v.z * cos + pz));

                Vector3 n = srcNorms[i];
                dstNorms.Add(new Vector3(n.x * cos + n.z * sen, n.y, -n.x * sen + n.z * cos));

                dstUvs.Add(srcUvs[i]);
            }

            if (acc.chave.usaTangentes && srcTangs != null)
            {
                List<Vector4> dstTangs = acc.tangentes;
                for (int i = 0; i < qtdVerts; i++)
                {
                    Vector4 t = srcTangs[i];
                    dstTangs.Add(new Vector4(t.x * cos + t.z * sen, t.y, -t.x * sen + t.z * cos, t.w));
                }
            }

            if (!pintar)
            {
                if (srcCores != null)
                {
                    for (int i = 0; i < qtdVerts; i++) dstCores.Add(srcCores[i]);
                }
                else
                {
                    for (int i = 0; i < qtdVerts; i++) dstCores.Add(Branco);
                }
            }
            else if (srcCores != null)
            {
                byte tr = tinta.r;
                byte tg = tinta.g;
                byte tb = tinta.b;
                for (int i = 0; i < qtdVerts; i++)
                {
                    Color32 c = srcCores[i];
                    dstCores.Add(new Color32(
                        (byte)((c.r * tr + 127) / 255),
                        (byte)((c.g * tg + 127) / 255),
                        (byte)((c.b * tb + 127) / 255),
                        c.a));
                }
            }
            else
            {
                for (int i = 0; i < qtdVerts; i++) dstCores.Add(tinta);
            }

            List<int> dstIndices = acc.indices;
            for (int i = 0; i < srcIndices.Length; i++)
            {
                dstIndices.Add(baseVertice + srcIndices[i]);
            }
        }

        private AcumuladorLote ObterOuCriarAcumulador(ChaveLote chave)
        {
            if (!gruposTemp.TryGetValue(chave, out AcumuladorLote acc))
            {
                acc = poolAcumuladores.Count > 0 ? poolAcumuladores.Pop() : new AcumuladorLote();
                acc.Limpar();
                acc.chave = chave;
                gruposTemp[chave] = acc;
                gruposAtivosTemp.Add(acc);
            }
            return acc;
        }

        private void DevolverAcumuladores()
        {
            for (int i = 0; i < gruposAtivosTemp.Count; i++)
            {
                AcumuladorLote acc = gruposAtivosTemp[i];
                acc.Limpar();
                poolAcumuladores.Push(acc);
            }
            gruposAtivosTemp.Clear();
            gruposTemp.Clear();
        }

        private void GarantirConteiner()
        {
            if (conteiner != null) return;
            var obj = new GameObject("Construcao3DCombinada");
            obj.layer = gameObject.layer;
            conteiner = obj.transform;
            conteiner.SetParent(transform, false);
            conteiner.localPosition = Vector3.zero;
            conteiner.localRotation = Quaternion.identity;
            conteiner.localScale = Vector3.one;
            obj.SetActive(isActiveAndEnabled);
        }

        private LoteSetor ObterOuCriarLote(Setor setor, int indice)
        {
            if (indice < setor.lotes.Count) return setor.lotes[indice];

            var obj = new GameObject($"Lote3D_{setor.chave.x}_{setor.chave.andar}_{setor.chave.z}_{indice}");
            obj.transform.SetParent(conteiner, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;

            var lote = new LoteSetor
            {
                objeto = obj,
                filtro = obj.AddComponent<MeshFilter>(),
                renderer = obj.AddComponent<MeshRenderer>(),
            };
            setor.lotes.Add(lote);
            return lote;
        }

        private static void DesligarLote(LoteSetor lote)
        {
            if (lote.malha != null) lote.malha.Clear(false);
            if (lote.renderer != null) lote.renderer.enabled = false;
            if (lote.objeto != null) lote.objeto.SetActive(false);
            lote.vertices = 0;
            lote.triangulos = 0;
        }

        private static void DestruirLote(LoteSetor lote)
        {
            if (lote.filtro != null) lote.filtro.sharedMesh = null;
            if (lote.malha != null)
            {
                DestruirObjeto(lote.malha);
                lote.malha = null;
            }
            if (lote.objeto != null)
            {
                DestruirObjeto(lote.objeto);
                lote.objeto = null;
            }
            lote.filtro = null;
            lote.renderer = null;
            lote.vertices = 0;
            lote.triangulos = 0;
        }

        private void AtualizarEstatisticas()
        {
            int setoresAtivos = 0;
            int triangulos = 0;
            int chamadas = 0;

            foreach (KeyValuePair<ChaveSetor, Setor> par in setores)
            {
                bool setorTemAtivo = false;
                List<LoteSetor> lotes = par.Value.lotes;
                for (int i = 0; i < lotes.Count; i++)
                {
                    LoteSetor lote = lotes[i];
                    if (lote.objeto != null && lote.objeto.activeSelf &&
                        lote.renderer != null && lote.renderer.enabled && lote.vertices > 0)
                    {
                        setorTemAtivo = true;
                        chamadas++;
                        triangulos += lote.triangulos;
                    }
                }
                if (setorTemAtivo) setoresAtivos++;
            }

            Setores = setoresAtivos;
            Triangulos = triangulos;
            Chamadas = chamadas;
        }

        // ---------- Extração única de moldes ----------

        private MoldePeca ObterMolde(string tipo)
        {
            if (string.IsNullOrEmpty(tipo)) return null;
            Dictionary<string, MoldePeca> cache = usarCaixasSimples ? cacheMoldesCaixas : cacheMoldesPrefabs;
            if (cache.TryGetValue(tipo, out MoldePeca pronto) && MoldeValido(pronto)) return pronto;

            MoldePeca molde = ExtrairMolde(tipo, usarCaixasSimples);
            cache[tipo] = molde;
            return molde;
        }

        private static bool MoldeValido(MoldePeca molde)
        {
            if (molde == null || molde.partes == null) return false;
            for (int i = 0; i < molde.partes.Length; i++)
            {
                if (molde.partes[i].chave.material == null) return false;
            }
            return true;
        }

        private static MoldePeca ExtrairMolde(string tipo, bool caixasSimples)
        {
            GameObject raiz = caixasSimples
                ? FabricaConstrucao.CriarCaixasSimples(tipo, null)
                : FabricaConstrucao.CriarModelo(tipo, null);
            if (raiz == null) return new MoldePeca { partes = Array.Empty<ParteMolde>() };

            bool ignorarFolha = tipo == TiposPeca.Porta;
            var grupos = new Dictionary<ChaveLote, AcumuladorLote>();
            var ordem = new List<AcumuladorLote>();
            var materiais = new List<Material>();
            var renderers = new List<MeshRenderer>();

            try
            {
                raiz.GetComponentsInChildren(true, renderers);
                for (int r = 0; r < renderers.Count; r++)
                {
                    MeshRenderer mr = renderers[r];
                    if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    if (ignorarFolha && PertenceAFolha(mr.transform, raiz.transform)) continue;
                    if (!mr.TryGetComponent(out MeshFilter mf)) continue;

                    Mesh malha = mf.sharedMesh;
                    if (malha == null || malha.vertexCount == 0 || malha.subMeshCount == 0) continue;
                    if (!malha.isReadable)
                    {
                        if (malhasAvisadas.Add(malha))
                        {
                            Debug.LogWarning($"[CombinadorConstrucao3D] Malha '{malha.name}' sem Read/Write (isReadable=false).");
                        }
                        continue;
                    }

                    materiais.Clear();
                    mr.GetSharedMaterials(materiais);
                    int limiteSub = Mathf.Min(malha.subMeshCount, materiais.Count);
                    if (limiteSub == 0) continue;

                    Matrix4x4 matriz = MatrizNoEspacoLocal(mf.transform, raiz.transform);
                    bool espelhada = matriz.determinant < 0f;
                    Matrix4x4 matrizNormal = matriz.inverse.transpose;

                    Vector3[] verts = malha.vertices;
                    Vector3[] norms = malha.normals;
                    Vector4[] tangs = malha.HasVertexAttribute(VertexAttribute.Tangent) ? malha.tangents : null;
                    Vector2[] uvs = malha.uv;
                    Color32[] cols = malha.HasVertexAttribute(VertexAttribute.Color) ? malha.colors32 : null;
                    bool temNorms = norms != null && norms.Length == verts.Length;
                    bool temUvs = uvs != null && uvs.Length == verts.Length;
                    bool temCols = cols != null && cols.Length == verts.Length;
                    bool temTangs = tangs != null && tangs.Length == verts.Length;
                    var mapa = new int[verts.Length];

                    for (int s = 0; s < limiteSub; s++)
                    {
                        Material mat = materiais[s];
                        if (mat == null || malha.GetTopology(s) != MeshTopology.Triangles || malha.GetIndexCount(s) == 0u)
                            continue;

                        bool usaTangentes = temTangs && MaterialUsaNormalMap(mat);
                        var chave = new ChaveLote(mat, mr.shadowCastingMode, mr.receiveShadows,
                            mr.gameObject.layer, usaTangentes);

                        if (!grupos.TryGetValue(chave, out AcumuladorLote acc))
                        {
                            acc = new AcumuladorLote { chave = chave };
                            grupos[chave] = acc;
                            ordem.Add(acc);
                        }

                        int[] subIndices = malha.GetTriangles(s);
                        for (int m = 0; m < mapa.Length; m++) mapa[m] = -1;

                        for (int i = 0; i < subIndices.Length; i++)
                        {
                            int orig = subIndices[i];
                            if (mapa[orig] >= 0) continue;

                            int novo = acc.vertices.Count;
                            mapa[orig] = novo;

                            acc.vertices.Add(matriz.MultiplyPoint3x4(verts[orig]));
                            Vector3 n = temNorms ? matrizNormal.MultiplyVector(norms[orig]).normalized : Vector3.up;
                            if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
                            acc.normais.Add(n);
                            acc.uvs.Add(temUvs ? uvs[orig] : Vector2.zero);

                            if (usaTangentes)
                            {
                                Vector4 tg = tangs[orig];
                                Vector3 dir = matriz.MultiplyVector(new Vector3(tg.x, tg.y, tg.z)).normalized;
                                acc.tangentes.Add(new Vector4(dir.x, dir.y, dir.z, espelhada ? -tg.w : tg.w));
                            }

                            Color32 cor = temCols ? cols[orig] : Branco;
                            if (cor.r != 255 || cor.g != 255 || cor.b != 255 || cor.a != 255)
                            {
                                acc.temCoresNaoBrancas = true;
                            }
                            acc.cores.Add(cor);
                        }

                        for (int i = 0; i + 2 < subIndices.Length; i += 3)
                        {
                            if (espelhada)
                            {
                                acc.indices.Add(mapa[subIndices[i]]);
                                acc.indices.Add(mapa[subIndices[i + 2]]);
                                acc.indices.Add(mapa[subIndices[i + 1]]);
                            }
                            else
                            {
                                acc.indices.Add(mapa[subIndices[i]]);
                                acc.indices.Add(mapa[subIndices[i + 1]]);
                                acc.indices.Add(mapa[subIndices[i + 2]]);
                            }
                        }
                    }
                }
            }
            finally
            {
                raiz.SetActive(false);
                DestruirObjeto(raiz);
            }

            var partes = new ParteMolde[ordem.Count];
            for (int i = 0; i < ordem.Count; i++)
            {
                AcumuladorLote acc = ordem[i];
                partes[i] = new ParteMolde
                {
                    chave = acc.chave,
                    vertices = acc.vertices.ToArray(),
                    normais = acc.normais.ToArray(),
                    tangentes = acc.chave.usaTangentes ? acc.tangentes.ToArray() : null,
                    uvs = acc.uvs.ToArray(),
                    cores = acc.temCoresNaoBrancas ? acc.cores.ToArray() : null,
                    indices = acc.indices.ToArray(),
                };
            }
            return new MoldePeca { partes = partes };
        }

        private static bool PertenceAFolha(Transform t, Transform raiz)
        {
            Transform atual = t;
            while (atual != null && atual != raiz)
            {
                if (FabricaConstrucao.EhFolhaPorta(atual)) return true;
                atual = atual.parent;
            }
            return false;
        }

        private static bool MaterialUsaNormalMap(Material mat)
        {
            if (mat == null) return false;
            if (mat.IsKeywordEnabled("_NORMALMAP")) return true;
            return mat.HasProperty(IdUsarNormal) && mat.GetFloat(IdUsarNormal) > 0.5f;
        }

        private static Matrix4x4 MatrizNoEspacoLocal(Transform origem, Transform referencia)
        {
            Matrix4x4 matriz = Matrix4x4.identity;
            Transform atual = origem;
            while (atual != null && atual != referencia)
            {
                matriz = Matrix4x4.TRS(atual.localPosition, atual.localRotation, atual.localScale) * matriz;
                atual = atual.parent;
            }
            return matriz;
        }

        private static ChaveSetor ChaveDe(PecaConstruida p)
        {
            Vector3Int setor = SetorDe(p.tipo, p.x, p.andar, p.z, p.lado);
            return new ChaveSetor(setor.x, setor.y, setor.z);
        }

        private static void DestruirObjeto(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
