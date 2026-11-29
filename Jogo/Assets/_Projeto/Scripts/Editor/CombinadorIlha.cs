using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Inimigos.Piratas;
using Jogo.Interacao;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
using Jogo.Mundo.Pirata;
using Jogo.Mundo.Savana;
using Jogo.Mundo.Vulcao;
using Jogo.Puzzles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// M5-01 — Combinador de malhas estáticas na montagem (Editor, zero custo em tempo de execução).
    ///
    /// Com o SRP Batcher ligado na URP, ligar GPU Instancing sozinho não substitui o batching de malhas
    /// repetidas (Plano-melhorias.md seção 0, item 6). O ganho real de chamadas de desenho e sombras no
    /// S24 FE vem de combinar, já na montagem da cena/prefab, as malhas estáticas não-interativas por
    /// setor espacial (grade 40×40 m nas ilhas) e por material:
    /// - Preserva 100% dos colisores primitivos nos objetos originais (só o visual é combinado).
    /// - Mantém fora da combinação: interativos (<see cref="IInteragivel"/>), puzzles (<see cref="Gatilho"/>,
    ///   <see cref="ControladorPuzzle"/>, <see cref="RecompensaPuzzle"/>), <see cref="Colecionavel"/>,
    ///   saques, <see cref="ZonaCalor"/>, <c>PontoEstresse</c>, tochas, partículas, billboards/animadores,
    ///   lava animada (<c>Jogo/Lava</c>) e materiais com <c>_ONDULAR</c> (algas).
    /// - Separa peças pequenas (<see cref="RaizIlha.EhDetalhe"/>) em grupos próprios na camada 8
    ///   (<see cref="RaizIlha.CamadaDetalhe"/>) e SEM sombra (<see cref="ShadowCastingMode.Off"/>),
    ///   para continuarem sendo cortadas de longe pela câmera e zerarem chamadas de sombra de props pequenos.
    /// - Combina vértices manualmente (preenchendo cor de vértice ausente com branco para não escurecer
    ///   peças misturadas com malhas iluminadas por tocha), usa índice 32 bits se passar de 65.535 vértices,
    ///   trata escalas espelhadas, salva os assets em disco e garante 0 flags Static (compatível com a
    ///   <see cref="OrigemFlutuante"/>).
    /// </summary>
    public static class CombinadorIlha
    {
        private const string Marca = "[CombinadorIlha]";
        private const int LimiteVerticesUInt16 = 65535;

        public struct ResultadoCombinacao
        {
            public int RenderersAnalisados;
            public int RenderersCombinados;
            public int RenderersMantidosFora;
            public int LotesCriados;
            public int LotesDetalheCamada8;
            public int LotesComSombra;
            public int TriangulosCombinados;
            public int ChamadasOriginaisCombinadas;
            public int ChamadasSombraOriginaisCombinadas;
        }

        private readonly struct ChaveGrupo : IEquatable<ChaveGrupo>
        {
            public readonly int SetorX;
            public readonly int SetorZ;
            public readonly Material Material;
            public readonly bool EhDetalhe;
            public readonly ShadowCastingMode Sombra;
            public readonly bool RecebeSombra;

            public ChaveGrupo(int sx, int sz, Material mat, bool ehDetalhe, ShadowCastingMode sombra, bool recebeSombra)
            {
                SetorX = sx;
                SetorZ = sz;
                Material = mat;
                EhDetalhe = ehDetalhe;
                Sombra = sombra;
                RecebeSombra = recebeSombra;
            }

            public bool Equals(ChaveGrupo outro)
            {
                return SetorX == outro.SetorX
                    && SetorZ == outro.SetorZ
                    && Material == outro.Material
                    && EhDetalhe == outro.EhDetalhe
                    && Sombra == outro.Sombra
                    && RecebeSombra == outro.RecebeSombra;
            }

            public override bool Equals(object obj) => obj is ChaveGrupo outro && Equals(outro);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = SetorX;
                    h = (h * 397) ^ SetorZ;
                    h = (h * 397) ^ (Material != null ? Material.GetInstanceID() : 0);
                    h = (h * 397) ^ (EhDetalhe ? 1 : 0);
                    h = (h * 397) ^ ((int)Sombra << 2);
                    h = (h * 397) ^ (RecebeSombra ? 16 : 0);
                    return h;
                }
            }
        }

        private struct EntradaSubmesh
        {
            public MeshFilter Filtro;
            public MeshRenderer Renderer;
            public int SubmeshIndex;
        }

        private sealed class CandidatoRenderer
        {
            public MeshFilter Filtro;
            public MeshRenderer Renderer;
            public bool EhDetalhe;
            public int SetorX;
            public int SetorZ;
            public ShadowCastingMode SombraOriginal;
            public ShadowCastingMode SombraCombinada;
            public bool RecebeSombra;
            public Material[] MateriaisPorSubmesh;
        }

        /// <summary>
        /// Combina as malhas estáticas não-interativas de uma ilha por setor espacial (grade <paramref name="tamanhoSetor"/> m)
        /// e por material, criando filhos diretos sob <paramref name="raizIlha"/> (um lote por setor para manter a
        /// ativação progressiva do <see cref="RaizIlha"/>).
        /// </summary>
        public static ResultadoCombinacao CombinarIlha(
            GameObject raizIlha,
            string pastaAssetsCombinados,
            string prefixoNome,
            float tamanhoSetor = 40f,
            IEnumerable<Transform> excluirSubarvores = null,
            bool usarLodNosDetalhes = false,
            float distanciaLodDetalhes = 60f)
        {
            if (raizIlha == null) throw new ArgumentNullException(nameof(raizIlha));
            return CombinarInterno(
                raizIlha,
                pastaAssetsCombinados,
                prefixoNome,
                tamanhoSetor: Mathf.Max(4f, tamanhoSetor),
                modoNavio: false,
                excluirSubarvores: excluirSubarvores,
                excluirRenderers: null,
                usarLodNosDetalhes: usarLodNosDetalhes,
                distanciaLodDetalhes: distanciaLodDetalhes);
        }

        /// <summary>
        /// Combina o casco e as peças decorativas fixas de um navio pirata por material e sombra, mantendo fora
        /// pontos fracos, atiradores, canhões, prancha, escadas de abordagem, containers, bandeiras e velas.
        /// </summary>
        public static ResultadoCombinacao CombinarNavio(
            GameObject raizNavio,
            string pastaAssetsCombinados,
            string prefixoNome,
            IEnumerable<Transform> excluirSubarvores = null,
            IEnumerable<Renderer> excluirRenderers = null)
        {
            if (raizNavio == null) throw new ArgumentNullException(nameof(raizNavio));
            return CombinarInterno(
                raizNavio,
                pastaAssetsCombinados,
                prefixoNome,
                tamanhoSetor: 0f,
                modoNavio: true,
                excluirSubarvores: excluirSubarvores,
                excluirRenderers: excluirRenderers,
                usarLodNosDetalhes: false,
                distanciaLodDetalhes: 0f);
        }

        /// <summary>
        /// Desliga projeção de sombra em props pequenos que ficaram fora da combinação (ex.: recursos coletáveis,
        /// minérios e colecionáveis pequenos no chão), reduzindo chamadas de sombra no interior e nas praias.
        /// </summary>
        public static int DesligarSombraEmPropsPequenosFora(GameObject raiz, float limiteTamanho = 1.6f)
        {
            if (raiz == null) return 0;
            int alterados = 0;
            MeshRenderer[] renderers = raiz.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.enabled || mr.shadowCastingMode == ShadowCastingMode.Off) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Vector3 tam = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                float maior = Mathf.Max(Mathf.Abs(tam.x), Mathf.Max(Mathf.Abs(tam.y), Mathf.Abs(tam.z)));
                if (maior > limiteTamanho) continue;

                // Mantém sombra somente em elementos grandes/estruturais; itens pequenos no chão dispensam shadow pass.
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (PrefabUtility.IsPartOfPrefabInstance(mr))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                alterados++;
            }
            return alterados;
        }

        private static ResultadoCombinacao CombinarInterno(
            GameObject raizObj,
            string pastaAssetsCombinados,
            string prefixoNome,
            float tamanhoSetor,
            bool modoNavio,
            IEnumerable<Transform> excluirSubarvores,
            IEnumerable<Renderer> excluirRenderers,
            bool usarLodNosDetalhes,
            float distanciaLodDetalhes)
        {
            var resultado = new ResultadoCombinacao();
            Transform raiz = raizObj.transform;
            Matrix4x4 invRaiz = raiz.worldToLocalMatrix;

            var setExcluirSubarvores = new HashSet<Transform>();
            if (excluirSubarvores != null)
            {
                foreach (Transform t in excluirSubarvores)
                    if (t != null) setExcluirSubarvores.Add(t);
            }

            var setExcluirRenderers = new HashSet<Renderer>();
            if (excluirRenderers != null)
            {
                foreach (Renderer r in excluirRenderers)
                    if (r != null) setExcluirRenderers.Add(r);
            }

            // 1. Coleta todos os MeshRenderers candidatos.
            MeshRenderer[] todos = raizObj.GetComponentsInChildren<MeshRenderer>(true);
            var candidatos = new List<CandidatoRenderer>(todos.Length);

            for (int i = 0; i < todos.Length; i++)
            {
                MeshRenderer mr = todos[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;

                resultado.RenderersAnalisados++;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                {
                    resultado.RenderersMantidosFora++;
                    continue;
                }

                if (!EhElegivel(mr, mf, raiz, modoNavio, setExcluirSubarvores, setExcluirRenderers, out Material[] matsPorSub))
                {
                    resultado.RenderersMantidosFora++;
                    continue;
                }

                bool ehDetalhe = !modoNavio && (mr.gameObject.layer == RaizIlha.CamadaDetalhe || RaizIlha.EhDetalhe(mf));
                ShadowCastingMode sombraOrig = mr.shadowCastingMode;
                // Peças pequenas/detalhes da ilha (camada 8) nunca lançam sombra.
                ShadowCastingMode sombraFinal = ehDetalhe ? ShadowCastingMode.Off : sombraOrig;

                int sx = 0, sz = 0;
                if (tamanhoSetor > 0f)
                {
                    Vector3 centroLocal = invRaiz.MultiplyPoint3x4(mf.transform.TransformPoint(mf.sharedMesh.bounds.center));
                    sx = Mathf.FloorToInt(centroLocal.x / tamanhoSetor);
                    sz = Mathf.FloorToInt(centroLocal.z / tamanhoSetor);
                }

                candidatos.Add(new CandidatoRenderer
                {
                    Filtro = mf,
                    Renderer = mr,
                    EhDetalhe = ehDetalhe,
                    SetorX = sx,
                    SetorZ = sz,
                    SombraOriginal = sombraOrig,
                    SombraCombinada = sombraFinal,
                    RecebeSombra = mr.receiveShadows,
                    MateriaisPorSubmesh = matsPorSub,
                });
            }

            if (candidatos.Count == 0)
            {
                Debug.Log($"{Marca} {prefixoNome}: nenhum renderer elegível para combinação.");
                return resultado;
            }

            // 2. Agrupa por (setor, material, detalhe, sombra, recebeSombra).
            //    Só combinamos grupos com >= 2 entradas OU quando o renderer tem múltiplos submeshes que se juntam a outros;
            //    renderers únicos isolados são mantidos como estão (ajustando camada/sombra se forem detalhe).
            var contagemPorChave = new Dictionary<ChaveGrupo, int>(32);
            for (int i = 0; i < candidatos.Count; i++)
            {
                CandidatoRenderer c = candidatos[i];
                for (int s = 0; s < c.MateriaisPorSubmesh.Length; s++)
                {
                    var chave = new ChaveGrupo(c.SetorX, c.SetorZ, c.MateriaisPorSubmesh[s], c.EhDetalhe, c.SombraCombinada, c.RecebeSombra);
                    contagemPorChave.TryGetValue(chave, out int n);
                    contagemPorChave[chave] = n + 1;
                }
            }

            var grupos = new Dictionary<ChaveGrupo, List<EntradaSubmesh>>(32);
            var candidatosEfetivos = new List<CandidatoRenderer>(candidatos.Count);

            for (int i = 0; i < candidatos.Count; i++)
            {
                CandidatoRenderer c = candidatos[i];
                bool algumGrupoComMaisDeUm = false;
                for (int s = 0; s < c.MateriaisPorSubmesh.Length; s++)
                {
                    var chave = new ChaveGrupo(c.SetorX, c.SetorZ, c.MateriaisPorSubmesh[s], c.EhDetalhe, c.SombraCombinada, c.RecebeSombra);
                    if (contagemPorChave.TryGetValue(chave, out int n) && n >= 2)
                    {
                        algumGrupoComMaisDeUm = true;
                        break;
                    }
                }

                if (!algumGrupoComMaisDeUm)
                {
                    // Renderer isolado no setor+material: não duplica malha; apenas aplica regra de detalhe/sombra.
                    if (c.EhDetalhe)
                    {
                        c.Renderer.gameObject.layer = RaizIlha.CamadaDetalhe;
                        c.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                        if (PrefabUtility.IsPartOfPrefabInstance(c.Renderer))
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(c.Renderer.gameObject);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(c.Renderer);
                        }
                    }
                    resultado.RenderersMantidosFora++;
                    continue;
                }

                candidatosEfetivos.Add(c);
                for (int s = 0; s < c.MateriaisPorSubmesh.Length; s++)
                {
                    var chave = new ChaveGrupo(c.SetorX, c.SetorZ, c.MateriaisPorSubmesh[s], c.EhDetalhe, c.SombraCombinada, c.RecebeSombra);
                    if (!grupos.TryGetValue(chave, out List<EntradaSubmesh> lista))
                    {
                        lista = new List<EntradaSubmesh>(16);
                        grupos[chave] = lista;
                    }
                    lista.Add(new EntradaSubmesh
                    {
                        Filtro = c.Filtro,
                        Renderer = c.Renderer,
                        SubmeshIndex = s,
                    });
                }
            }

            if (grupos.Count == 0)
            {
                Debug.Log($"{Marca} {prefixoNome}: nenhum grupo com >= 2 peças para combinar.");
                return resultado;
            }

            GarantirPasta(pastaAssetsCombinados);

            // 3. Habilita temporariamente isReadable nos FBX necessários e restaura ao terminar.
            var importadoresParaRestaurar = LiberarLeituraFbx(candidatosEfetivos);
            var caminhosGerados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                // Ordena chaves de forma determinística para assets e hierarquia idênticos a cada montagem.
                var chavesOrdenadas = new List<ChaveGrupo>(grupos.Keys);
                chavesOrdenadas.Sort((a, b) =>
                {
                    int cmp = a.SetorX.CompareTo(b.SetorX);
                    if (cmp != 0) return cmp;
                    cmp = a.SetorZ.CompareTo(b.SetorZ);
                    if (cmp != 0) return cmp;
                    cmp = a.EhDetalhe.CompareTo(b.EhDetalhe);
                    if (cmp != 0) return cmp;
                    cmp = ((int)a.Sombra).CompareTo((int)b.Sombra);
                    if (cmp != 0) return cmp;
                    cmp = a.RecebeSombra.CompareTo(b.RecebeSombra);
                    if (cmp != 0) return cmp;
                    string na = a.Material != null ? a.Material.name : "";
                    string nb = b.Material != null ? b.Material.name : "";
                    return string.CompareOrdinal(na, nb);
                });

                var paisPorSetor = new Dictionary<(int sx, int sz), Transform>(8);
                Transform conteinerNavio = null;
                if (modoNavio)
                {
                    var objCont = new GameObject("MalhasCombinadas_" + prefixoNome);
                    objCont.transform.SetParent(raiz, false);
                    objCont.transform.localPosition = Vector3.zero;
                    objCont.transform.localRotation = Quaternion.identity;
                    objCont.transform.localScale = Vector3.one;
                    LimparFlagsStatic(objCont);
                    conteinerNavio = objCont.transform;
                }

                var renderersCombinadosOk = new HashSet<MeshRenderer>();
                var contadorNomeAsset = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                for (int g = 0; g < chavesOrdenadas.Count; g++)
                {
                    ChaveGrupo chave = chavesOrdenadas[g];
                    List<EntradaSubmesh> entradas = grupos[chave];

                    Mesh malhaComb = ConstruirMalhaCombinada(
                        entradas,
                        invRaiz,
                        precisaTangentes: chave.Material != null && chave.Material.IsKeywordEnabled("_NORMALMAP"),
                        out int trisGerados,
                        out List<MeshRenderer> usadosNoGrupo);

                    if (malhaComb == null || trisGerados == 0) continue;

                    string matNome = SanitizarNome(chave.Material != null ? chave.Material.name : "SemMat");
                    string sufixoCamada = chave.EhDetalhe ? "Det8" : "Prin";
                    string sufixoSombra = chave.Sombra != ShadowCastingMode.Off ? "SOn" : "SOff";
                    string baseNome = modoNavio
                        ? $"{prefixoNome}_{matNome}_{sufixoSombra}"
                        : $"{prefixoNome}_S{chave.SetorX}_{chave.SetorZ}_{sufixoCamada}_{sufixoSombra}_{matNome}";

                    contadorNomeAsset.TryGetValue(baseNome, out int rep);
                    contadorNomeAsset[baseNome] = rep + 1;
                    string nomeFinal = rep == 0 ? baseNome : $"{baseNome}_{rep}";
                    malhaComb.name = nomeFinal;

                    string caminhoAsset = $"{pastaAssetsCombinados}/{nomeFinal}.asset";
                    Mesh malhaAsset = SalvarMalhaAsset(caminhoAsset, malhaComb);
                    caminhosGerados.Add(caminhoAsset);

                    Transform paiDestino;
                    if (modoNavio)
                    {
                        paiDestino = conteinerNavio;
                    }
                    else
                    {
                        var coord = (chave.SetorX, chave.SetorZ);
                        if (!paisPorSetor.TryGetValue(coord, out paiDestino))
                        {
                            var loteSetor = new GameObject($"Lote_Comb_Setor_{chave.SetorX}_{chave.SetorZ}");
                            loteSetor.transform.SetParent(raiz, false);
                            loteSetor.transform.localPosition = Vector3.zero;
                            loteSetor.transform.localRotation = Quaternion.identity;
                            loteSetor.transform.localScale = Vector3.one;
                            LimparFlagsStatic(loteSetor);
                            paiDestino = loteSetor.transform;
                            paisPorSetor[coord] = paiDestino;
                        }
                    }

                    var objComb = new GameObject(nomeFinal);
                    objComb.transform.SetParent(paiDestino, false);
                    objComb.transform.localPosition = Vector3.zero;
                    objComb.transform.localRotation = Quaternion.identity;
                    objComb.transform.localScale = Vector3.one;
                    objComb.layer = chave.EhDetalhe ? RaizIlha.CamadaDetalhe : 0;
                    LimparFlagsStatic(objComb);

                    objComb.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                    var mrComb = objComb.AddComponent<MeshRenderer>();
                    mrComb.sharedMaterial = chave.Material;
                    mrComb.shadowCastingMode = chave.Sombra;
                    mrComb.receiveShadows = chave.RecebeSombra;

                    if (usarLodNosDetalhes && chave.EhDetalhe && distanciaLodDetalhes > 1f)
                    {
                        ConfigurarLodSimples(objComb, mrComb, malhaAsset.bounds, distanciaLodDetalhes);
                    }

                    resultado.LotesCriados++;
                    if (chave.EhDetalhe) resultado.LotesDetalheCamada8++;
                    if (chave.Sombra != ShadowCastingMode.Off) resultado.LotesComSombra++;
                    resultado.TriangulosCombinados += trisGerados;

                    for (int u = 0; u < usadosNoGrupo.Count; u++)
                        renderersCombinadosOk.Add(usadosNoGrupo[u]);
                }

                // 4. Desliga/limpa somente os renderizadores originais que entraram efetivamente nas malhas combinadas.
                for (int i = 0; i < candidatosEfetivos.Count; i++)
                {
                    CandidatoRenderer c = candidatosEfetivos[i];
                    if (!renderersCombinadosOk.Contains(c.Renderer))
                    {
                        resultado.RenderersMantidosFora++;
                        continue;
                    }

                    resultado.RenderersCombinados++;
                    int slots = c.MateriaisPorSubmesh.Length;
                    resultado.ChamadasOriginaisCombinadas += slots;
                    if (c.SombraOriginal != ShadowCastingMode.Off)
                        resultado.ChamadasSombraOriginaisCombinadas += slots;

                    if (modoNavio)
                    {
                        GameObject go = c.Renderer.gameObject;
                        Object.DestroyImmediate(c.Renderer);
                        if (c.Filtro != null) Object.DestroyImmediate(c.Filtro);
                        LimparObjetoDecorativoVazio(go, raiz);
                    }
                    else
                    {
                        c.Renderer.enabled = false;
                        c.Filtro.sharedMesh = null;
                        if (PrefabUtility.IsPartOfPrefabInstance(c.Renderer))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(c.Renderer);
                        if (PrefabUtility.IsPartOfPrefabInstance(c.Filtro))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(c.Filtro);
                    }
                }

                RemoverAssetsCombinadosAntigos(pastaAssetsCombinados, prefixoNome, caminhosGerados);
            }
            finally
            {
                RestaurarLeituraFbx(importadoresParaRestaurar);
            }

            Debug.Log(
                $"{Marca} {prefixoNome}: {resultado.RenderersCombinados}/{resultado.RenderersAnalisados} renderers combinados " +
                $"({resultado.ChamadasOriginaisCombinadas} chamadas -> {resultado.LotesCriados} lotes; " +
                $"sombra {resultado.ChamadasSombraOriginaisCombinadas} -> {resultado.LotesComSombra}; " +
                $"detalhe camada 8: {resultado.LotesDetalheCamada8} lotes; " +
                $"fora: {resultado.RenderersMantidosFora}; triângulos combinados: {resultado.TriangulosCombinados}).");

            return resultado;
        }

        private static bool EhElegivel(
            MeshRenderer mr,
            MeshFilter mf,
            Transform raiz,
            bool modoNavio,
            HashSet<Transform> excluirSubarvores,
            HashSet<Renderer> excluirRenderers,
            out Material[] materiaisPorSubmesh)
        {
            materiaisPorSubmesh = null;

            if (setContainsRenderer(excluirRenderers, mr)) return false;

            // Percorre a cadeia até a raiz (sem incluir a própria raiz, que tem RaizIlha ou NavioPirata).
            Transform t = mr.transform;
            while (t != null && t != raiz)
            {
                if (excluirSubarvores.Contains(t)) return false;

                GameObject go = t.gameObject;
                if (TemComponenteExcluido(go, modoNavio)) return false;
                if (TemNomeExcluido(go.name, modoNavio)) return false;

                t = t.parent;
            }

            // Também rejeita se houver ParticleSystemRenderer ou se algum componente de exclusão estiver no próprio objeto.
            Mesh mesh = mf.sharedMesh;
            int subCount = Math.Max(1, mesh.subMeshCount);
            Material[] sharedMats = mr.sharedMaterials;
            if (sharedMats == null || sharedMats.Length == 0) return false;

            var mats = new Material[subCount];
            for (int s = 0; s < subCount; s++)
            {
                Material mat = sharedMats[Mathf.Min(s, sharedMats.Length - 1)];
                if (!MaterialElegivel(mat)) return false;
                mats[s] = mat;
            }

            materiaisPorSubmesh = mats;
            return true;
        }

        private static bool setContainsRenderer(HashSet<Renderer> set, Renderer r)
        {
            return set != null && set.Contains(r);
        }

        private static bool TemComponenteExcluido(GameObject go, bool modoNavio)
        {
            // Qualquer interagível, puzzle, colecionável, saque, zona de calor ou animador fica fora da combinação.
            if (go.GetComponent<IInteragivel>() != null) return true;
            if (go.GetComponent<Gatilho>() != null) return true;
            if (go.GetComponent<ControladorPuzzle>() != null) return true;
            if (go.GetComponent<Colecionavel>() != null) return true;
            if (go.GetComponent<RecompensaPuzzle>() != null) return true;
            if (go.GetComponent<ZonaCalor>() != null) return true;
            if (go.GetComponent<HaloTochaBillboard>() != null) return true;
            if (go.GetComponent<AnimadorVaporCinzas>() != null) return true;
            if (go.GetComponent<EmissorFumacaVulcao>() != null) return true;
            if (go.GetComponent<ParticleSystem>() != null) return true;
            if (go.GetComponent<LODGroup>() != null) return true;
            if (go.GetComponent<ColetavelIlha>() != null) return true;
            if (go.GetComponent<ColetavelNucleoFarol>() != null) return true;
            if (go.GetComponent<BauSubmersoInteragivel>() != null) return true;
            if (go.GetComponent<InteragivelPinturaRupestre>() != null) return true;
            if (go.GetComponent<InteragivelPocaReflexo>() != null) return true;
            if (go.GetComponent<InteragivelDiarioCapitao>() != null) return true;
            if (go.GetComponent<SincronizarDiscosCofre>() != null) return true;

            if (modoNavio)
            {
                if (go.GetComponent<PontoFracoNavio>() != null) return true;
                if (go.GetComponent<CanhaoPirata>() != null) return true;
                if (go.GetComponent<AtiradorPirata>() != null) return true;
                if (go.GetComponent<PranchaAbordagem>() != null) return true;
                if (go.GetComponent<ContainerSaqueNavio>() != null) return true;
            }

            return false;
        }

        private static bool TemNomeExcluido(string nome, bool modoNavio)
        {
            if (string.IsNullOrEmpty(nome)) return false;

            if (!modoNavio)
            {
                // Terreno, casca do morro da caverna e cratera já são 1 malha grande cada (com MeshCollider próprio).
                if (nome.StartsWith("Terreno_", StringComparison.Ordinal)) return true;
                if (nome == "AbobadaCaverna" || nome == "Cratera_Vulcao") return true;
                if (nome == "PontoEstresse") return true;

                // Tochas, chamas, halos e lava animada ficam sempre fora da combinação.
                if (nome.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (nome.IndexOf("Chama", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (nome.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (nome.StartsWith("RioLava", StringComparison.Ordinal)) return true;
                if (nome == "LavaCratera") return true;
            }
            else
            {
                if (nome == "BandeiraPirata" || nome == "BandeiraBranca") return true;
                if (nome == "VelaInteira" || nome == "VelaRasgada" || nome == "VelasInteiras" || nome == "VelasRasgadas") return true;
                if (nome.StartsWith("Destaque", StringComparison.Ordinal)) return true;
            }

            return false;
        }

        private static bool MaterialElegivel(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            if (mat.renderQueue >= (int)RenderQueue.Transparent) return false;
            if (mat.shader.name == "Jogo/Lava") return false;
            // Materiais com _ONDULAR dependem do espaço local (posicao.z) de cada objeto (ex.: algas).
            if (mat.IsKeywordEnabled("_ONDULAR")) return false;
            if (mat.HasProperty("_UsarOndulacao") && mat.GetFloat("_UsarOndulacao") > 0.5f) return false;
            return true;
        }

        private static Mesh ConstruirMalhaCombinada(
            List<EntradaSubmesh> entradas,
            Matrix4x4 invRaiz,
            bool precisaTangentes,
            out int triangulosGerados,
            out List<MeshRenderer> usados)
        {
            triangulosGerados = 0;
            usados = new List<MeshRenderer>(entradas.Count);

            int estVerts = 0;
            int estTris = 0;
            bool algumTemUv = false;
            bool algumTemCor = false;

            for (int i = 0; i < entradas.Count; i++)
            {
                Mesh m = entradas[i].Filtro.sharedMesh;
                if (m == null || !m.isReadable) continue;
                int s = entradas[i].SubmeshIndex;
                if (s >= m.subMeshCount) continue;

                estVerts += m.vertexCount;
                estTris += (int)m.GetIndexCount(s);
                if (m.uv != null && m.uv.Length == m.vertexCount) algumTemUv = true;
                if ((m.colors32 != null && m.colors32.Length == m.vertexCount)
                    || (m.colors != null && m.colors.Length == m.vertexCount))
                {
                    algumTemCor = true;
                }
            }

            if (estTris == 0) return null;

            var verts = new List<Vector3>(estVerts);
            var norms = new List<Vector3>(estVerts);
            var uvs = algumTemUv ? new List<Vector2>(estVerts) : null;
            var cores = algumTemCor ? new List<Color32>(estVerts) : null;
            var tangs = precisaTangentes ? new List<Vector4>(estVerts) : null;
            var tris = new List<int>(estTris);
            var branco = new Color32(255, 255, 255, 255);

            for (int i = 0; i < entradas.Count; i++)
            {
                EntradaSubmesh e = entradas[i];
                Mesh m = e.Filtro.sharedMesh;
                if (m == null || !m.isReadable)
                {
                    Debug.LogWarning($"{Marca} Malha não legível ignorada na combinação: {e.Filtro.name}");
                    continue;
                }
                if (e.SubmeshIndex >= m.subMeshCount) continue;

                int[] subTris = m.GetTriangles(e.SubmeshIndex);
                if (subTris == null || subTris.Length < 3) continue;

                Vector3[] mv = m.vertices;
                Vector3[] mn = m.normals;
                Vector2[] muv = m.uv;
                Color32[] mc32 = m.colors32;
                Vector4[] mt = precisaTangentes ? m.tangents : null;

                bool temN = mn != null && mn.Length == mv.Length;
                bool temUv = muv != null && muv.Length == mv.Length;
                bool temCor = mc32 != null && mc32.Length == mv.Length;
                bool temTang = mt != null && mt.Length == mv.Length;

                Matrix4x4 mat = invRaiz * e.Filtro.transform.localToWorldMatrix;
                float det = mat.determinant;
                bool inverterWinding = det < 0f;
                bool matrizInvertivel = Mathf.Abs(det) > 1e-10f;
                Matrix4x4 matNorm = matrizInvertivel ? mat.inverse.transpose : Matrix4x4.identity;

                // Compacta somente os vértices efetivamente usados por este submesh (evita inflar vértices em malhas multi-submesh).
                var mapa = new Dictionary<int, int>(subTris.Length / 2);
                for (int t = 0; t < subTris.Length; t += 3)
                {
                    int o0 = subTris[t];
                    int o1 = subTris[t + (inverterWinding ? 2 : 1)];
                    int o2 = subTris[t + (inverterWinding ? 1 : 2)];

                    tris.Add(AdicionarVertice(o0, mapa, mat, matNorm, inverterWinding, mv, mn, muv, mc32, mt,
                        temN, temUv, temCor, temTang, branco, verts, norms, uvs, cores, tangs));
                    tris.Add(AdicionarVertice(o1, mapa, mat, matNorm, inverterWinding, mv, mn, muv, mc32, mt,
                        temN, temUv, temCor, temTang, branco, verts, norms, uvs, cores, tangs));
                    tris.Add(AdicionarVertice(o2, mapa, mat, matNorm, inverterWinding, mv, mn, muv, mc32, mt,
                        temN, temUv, temCor, temTang, branco, verts, norms, uvs, cores, tangs));
                }

                usados.Add(e.Renderer);
            }

            if (tris.Count < 3 || verts.Count == 0) return null;

            var malha = new Mesh();
            malha.indexFormat = verts.Count > LimiteVerticesUInt16 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.SetVertices(verts);
            malha.SetNormals(norms);
            if (uvs != null) malha.SetUVs(0, uvs);
            if (cores != null) malha.SetColors(cores);
            if (tangs != null) malha.SetTangents(tangs);
            malha.SetTriangles(tris, 0);
            malha.RecalculateBounds();
            triangulosGerados = tris.Count / 3;
            return malha;
        }

        private static int AdicionarVertice(
            int orig,
            Dictionary<int, int> mapa,
            Matrix4x4 mat,
            Matrix4x4 matNorm,
            bool inverterWinding,
            Vector3[] mv,
            Vector3[] mn,
            Vector2[] muv,
            Color32[] mc32,
            Vector4[] mt,
            bool temN,
            bool temUv,
            bool temCor,
            bool temTang,
            Color32 branco,
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<Color32> cores,
            List<Vector4> tangs)
        {
            if (mapa.TryGetValue(orig, out int novo)) return novo;

            novo = verts.Count;
            mapa[orig] = novo;

            verts.Add(mat.MultiplyPoint3x4(mv[orig]));
            Vector3 n = temN ? matNorm.MultiplyVector(mn[orig]) : Vector3.up;
            norms.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);

            if (uvs != null) uvs.Add(temUv ? muv[orig] : Vector2.zero);
            if (cores != null) cores.Add(temCor ? mc32[orig] : branco);
            if (tangs != null)
            {
                if (temTang)
                {
                    Vector4 tg = mt[orig];
                    Vector3 dir = mat.MultiplyVector(new Vector3(tg.x, tg.y, tg.z));
                    dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.right;
                    tangs.Add(new Vector4(dir.x, dir.y, dir.z, inverterWinding ? -tg.w : tg.w));
                }
                else
                {
                    tangs.Add(new Vector4(1f, 0f, 0f, 1f));
                }
            }

            return novo;
        }

        private static List<string> LiberarLeituraFbx(List<CandidatoRenderer> candidatos)
        {
            var restaurar = new List<string>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < candidatos.Count; i++)
            {
                Mesh m = candidatos[i].Filtro.sharedMesh;
                if (m == null || m.isReadable) continue;

                string caminho = AssetDatabase.GetAssetPath(m);
                if (string.IsNullOrEmpty(caminho) || !vistos.Add(caminho)) continue;

                var imp = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (imp != null && !imp.isReadable)
                {
                    imp.isReadable = true;
                    imp.SaveAndReimport();
                    restaurar.Add(caminho);
                }
            }

            return restaurar;
        }

        private static void RestaurarLeituraFbx(List<string> caminhos)
        {
            if (caminhos == null || caminhos.Count == 0) return;
            for (int i = 0; i < caminhos.Count; i++)
            {
                var imp = AssetImporter.GetAtPath(caminhos[i]) as ModelImporter;
                if (imp == null || !imp.isReadable) continue;
                imp.isReadable = false;
                imp.SaveAndReimport();
            }
        }

        private static void ConfigurarLodSimples(GameObject obj, MeshRenderer mr, Bounds bounds, float distanciaCorte)
        {
            float tamanho = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            // Altura relativa estimada para FOV vertical de 60° (2 * tan(30°) = 1.1547), limitada para não sumir perto.
            float alturaRel = Mathf.Clamp(tamanho / (distanciaCorte * 1.1547f), 0.03f, 0.22f);
            var lod = obj.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(alturaRel, new Renderer[] { mr }) });
            lod.RecalculateBounds();
        }

        private static void LimparObjetoDecorativoVazio(GameObject go, Transform raiz)
        {
            while (go != null && go.transform != raiz)
            {
                Transform t = go.transform;
                if (t.childCount > 0) break;
                Component[] comps = go.GetComponents<Component>();
                if (comps.Length > 1) break; // preserva objetos com Collider ou scripts
                GameObject pai = t.parent != null ? t.parent.gameObject : null;
                Object.DestroyImmediate(go);
                go = pai;
            }
        }

        private static Mesh SalvarMalhaAsset(string caminho, Mesh origem)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            bool existe = malha != null;
            if (existe) malha.Clear(false);
            else malha = new Mesh();

            malha.name = origem.name;
            malha.indexFormat = origem.indexFormat;
            malha.vertices = origem.vertices;
            malha.normals = origem.normals;
            if (origem.uv != null && origem.uv.Length == origem.vertexCount) malha.uv = origem.uv;
            if (origem.colors32 != null && origem.colors32.Length == origem.vertexCount) malha.colors32 = origem.colors32;
            if (origem.tangents != null && origem.tangents.Length == origem.vertexCount) malha.tangents = origem.tangents;
            malha.SetTriangles(origem.triangles, 0);
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        private static void RemoverAssetsCombinadosAntigos(string pastaAssets, string prefixoNome, HashSet<string> manter)
        {
            string pastaAbsoluta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", pastaAssets));
            if (!Directory.Exists(pastaAbsoluta)) return;

            string[] arquivos = Directory.GetFiles(pastaAbsoluta, prefixoNome + "_*.asset", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < arquivos.Length; i++)
            {
                string nomeArq = Path.GetFileName(arquivos[i]);
                string caminhoAsset = pastaAssets + "/" + nomeArq;
                if (!manter.Contains(caminhoAsset))
                    AssetDatabase.DeleteAsset(caminhoAsset);
            }
        }

        private static string SanitizarNome(string nome)
        {
            if (string.IsNullOrEmpty(nome)) return "Mat";
            char[] chars = nome.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) chars[i] = '_';
            }
            return new string(chars);
        }

        private static void LimparFlagsStatic(GameObject go)
        {
            go.isStatic = false;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
        }

        private static void GarantirPasta(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            if (barra <= 0) return;
            GarantirPasta(caminho.Substring(0, barra));
            AssetDatabase.CreateFolder(caminho.Substring(0, barra), caminho.Substring(barra + 1));
        }
    }
}
