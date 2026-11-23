using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Protótipo técnico da fase E1c (GDD v1.1): roda sozinho na cena de estresse quando o APK
    /// é compilado com o símbolo PROTOTIPO_E1C, medindo no aparelho os 3 maiores riscos da expansão:
    ///   1) Carregamento/ativação em lotes/descarga de uma ilha aditiva (~40 mil tri) com OrigemFlutuante;
    ///   2) 4 personagens animados (PirataTeste) com 1 material compartilhado e 2 ossos/vértice na jangada;
    ///   3) Tocha global no Jogo/Toon + cristais Jogo/Emissivo nos 3 perfis (Baixo, Médio e Alto).
    /// </summary>
    public class PrototipoE1c : MonoBehaviour
    {
#if PROTOTIPO_E1C
        private const string NomeCenaIlha = "IlhaTeste";
        private const string CaminhoPrefabPirata = "Prototipo/PirataTeste";
        private const int TotalCiclosIlha = 4;
        private const float IntervaloCicloIlhaSegundos = 25f;
        private const float EsperaIlhaCarregadaSegundos = 10f;
        private const float EsperaInicialSegundos = 5f;
        private const float DistanciaIlhaMetros = 60f;
        private const float DeslocamentoLateralIlhaMetros = 12f;
        private const int ObjetosPorLote = 16;
        private const float DistanciaSombraLigarQuad = 14f * 14f;
        private const float DistanciaSombraDesligarQuad = 16f * 16f;
        private const float Megabyte = 1024f * 1024f;

        private static readonly int HashCorrendo = Animator.StringToHash("Correndo");
        private static readonly int[] OrdemPerfis = { 0, 1, 2 }; // Baixo, Medio, Alto

        private struct EstadoPirata
        {
            public Transform raiz;
            public Animator animador;
            public SkinnedMeshRenderer malha;
            public Vector3 centroLocal;
            public float raio;
            public float angulo;
            public float velocidadeAngular;
            public float tempoEstado;
            public bool correndo;
            public bool sombraAtiva;
        }

        private readonly EstadoPirata[] piratas = new EstadoPirata[4];
        private readonly List<GameObject> raizesCena = new List<GameObject>(8);
        private readonly List<GameObject> filhosIlha = new List<GameObject>(384);

        private Jangada jangada;
        private Camera cameraAtual;
        private LuzTocha tocha;
        private Transform raizIlhaAtiva;
        private string[] nomesPerfis;

        private int quantidadePiratas;
        private int indicePerfil = -1;
        private bool ativo;
        private bool monitorarPiorQuadro;
        private float piorQuadroMs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Criar()
        {
            if (FindAnyObjectByType<PrototipoE1c>() != null) return;
            var objeto = new GameObject("PrototipoE1c");
            DontDestroyOnLoad(objeto);
            objeto.AddComponent<PrototipoE1c>();
        }

        private IEnumerator Start()
        {
            // Espera Partida e CenaEstresse terminarem de montar a jangada 10x10.
            yield return null;
            yield return null;
            yield return null;

            if (FindAnyObjectByType<CenaEstresse>() == null)
            {
                Destroy(gameObject);
                yield break;
            }

            jangada = FindAnyObjectByType<Jangada>();
            if (jangada == null)
            {
                Debug.LogError("[E1c] Não achei a jangada na cena de estresse.");
                Destroy(gameObject);
                yield break;
            }

            // Impede que o jogador morra de fome/sede durante o teste automático longo.
            if (Partida.Instancia != null) Partida.Instancia.Invencivel = true;

            nomesPerfis = QualitySettings.names;
            GarantirTochaNaCamera();
            CriarPiratas();

            ativo = true;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[E1c] iniciado piratas={0} mem_mb={1:0.0}",
                quantidadePiratas, MemoriaMb()));

            StartCoroutine(CicloIlhaAditiva());
        }

        private void Update()
        {
            float dtReal = Time.unscaledDeltaTime;
            if (monitorarPiorQuadro)
            {
                float ms = dtReal * 1000f;
                if (ms > piorQuadroMs) piorQuadroMs = ms;
            }

            if (!ativo) return;

            if (cameraAtual == null) GarantirTochaNaCamera();

            // Revisão do Codex: o perfil não troca mais por tempo (misturava perfis na medição);
            // ele muda no começo de cada ciclo da ilha, fora da janela medida.

            AtualizarPiratas(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (raizIlhaAtiva != null)
            {
                OrigemFlutuante.RemoverRaiz(raizIlhaAtiva);
                raizIlhaAtiva = null;
            }
            LuzTocha.DesligarGlobal();
        }

        // ---------- 5c: Tocha na câmera e perfis de qualidade ----------

        private void GarantirTochaNaCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cameraAtual = cam;

            if (tocha != null)
            {
                if (tocha.transform.parent != cam.transform)
                {
                    tocha.transform.SetParent(cam.transform, false);
                    tocha.transform.localPosition = Vector3.zero;
                    tocha.transform.localRotation = Quaternion.identity;
                }
                return;
            }

            var objetoTocha = new GameObject("TochaPrototipoE1c");
            objetoTocha.transform.SetParent(cam.transform, false);
            objetoTocha.transform.localPosition = Vector3.zero;
            objetoTocha.transform.localRotation = Quaternion.identity;
            tocha = objetoTocha.AddComponent<LuzTocha>();
            tocha.Configurar(new Color(1f, 0.68f, 0.32f, 1f), 1.8f, 16f, new Vector3(0.35f, -0.15f, 0.45f));
        }

        private void AplicarProximoPerfil()
        {
            indicePerfil = (indicePerfil + 1) % OrdemPerfis.Length;
            int perfil = OrdemPerfis[indicePerfil];
            int limite = QualitySettings.count - 1;
            if (perfil > limite) perfil = limite;

            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            if (gerenciador != null)
            {
                gerenciador.DefinirModo(false, perfil);
            }
            else
            {
                QualitySettings.SetQualityLevel(perfil, true);
            }

            string nome = (nomesPerfis != null && perfil >= 0 && perfil < nomesPerfis.Length)
                ? nomesPerfis[perfil]
                : perfil.ToString(CultureInfo.InvariantCulture);
            Debug.Log("[E1c] perfil=" + nome);
        }

        // ---------- 5b: 4 Piratas na jangada ----------

        private void CriarPiratas()
        {
            GameObject prefab = Resources.Load<GameObject>(CaminhoPrefabPirata);
            if (prefab == null)
            {
                Debug.LogError("[E1c] Prefab ausente em Resources/" + CaminhoPrefabPirata + ". Rode MontarPrototipoE1c.Montar.");
                return;
            }

            // Posições locais na metade frontal da jangada 10x10 (visíveis à câmera, longe das estações).
            Vector3[] centros =
            {
                new Vector3(-3.0f, 0.02f, 3.6f),
                new Vector3( 0.0f, 0.02f, 4.3f),
                new Vector3( 2.4f, 0.02f, 3.1f),
                new Vector3(-1.4f, 0.02f, 1.9f),
            };
            float[] raios = { 1.45f, 1.55f, 1.35f, 1.25f };
            float[] duracoesIniciais = { 3.5f, 2.0f, 4.5f, 2.8f };
            bool[] comecaCorrendo = { true, false, true, false };

            quantidadePiratas = 0;
            for (int i = 0; i < piratas.Length; i++)
            {
                GameObject instancia = Instantiate(prefab, jangada.transform, false);
                instancia.name = "PirataTeste_" + (i + 1);

                float anguloInicial = i * 1.57f;
                Vector3 pos = centros[i] + new Vector3(Mathf.Cos(anguloInicial), 0f, Mathf.Sin(anguloInicial)) * raios[i];
                instancia.transform.localPosition = pos;

                Animator anim = instancia.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    anim.applyRootMotion = false;
                    anim.SetBool(HashCorrendo, comecaCorrendo[i]);
                }

                SkinnedMeshRenderer smr = instancia.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr != null)
                {
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                }

                piratas[quantidadePiratas] = new EstadoPirata
                {
                    raiz = instancia.transform,
                    animador = anim,
                    malha = smr,
                    centroLocal = centros[i],
                    raio = raios[i],
                    angulo = anguloInicial,
                    velocidadeAngular = (i % 2 == 0 ? 1f : -1f) * (2.2f / raios[i]),
                    tempoEstado = duracoesIniciais[i],
                    correndo = comecaCorrendo[i],
                    sombraAtiva = false,
                };
                quantidadePiratas++;
            }
        }

        private void AtualizarPiratas(float dt)
        {
            if (quantidadePiratas == 0 || dt <= 0f) return;
            bool temCam = cameraAtual != null;
            Vector3 posCam = temCam ? cameraAtual.transform.position : Vector3.zero;

            for (int i = 0; i < quantidadePiratas; i++)
            {
                ref EstadoPirata p = ref piratas[i];
                if (p.raiz == null) continue;

                p.tempoEstado -= dt;
                if (p.tempoEstado <= 0f)
                {
                    p.correndo = !p.correndo;
                    p.tempoEstado = p.correndo ? (3.6f + i * 0.45f) : (2.2f + i * 0.35f);
                    if (p.animador != null) p.animador.SetBool(HashCorrendo, p.correndo);
                }

                if (p.correndo)
                {
                    p.angulo += p.velocidadeAngular * dt;
                    if (p.angulo > Mathf.PI * 2f) p.angulo -= Mathf.PI * 2f;
                    else if (p.angulo < 0f) p.angulo += Mathf.PI * 2f;

                    float cos = Mathf.Cos(p.angulo);
                    float sin = Mathf.Sin(p.angulo);
                    p.raiz.localPosition = new Vector3(
                        p.centroLocal.x + cos * p.raio,
                        p.centroLocal.y,
                        p.centroLocal.z + sin * p.raio);

                    // Tangente do círculo no sentido do movimento.
                    float sinal = p.velocidadeAngular >= 0f ? 1f : -1f;
                    Vector3 direcao = new Vector3(-sin * sinal, 0f, cos * sinal);
                    if (direcao.sqrMagnitude > 0.0001f)
                    {
                        p.raiz.localRotation = Quaternion.LookRotation(direcao, Vector3.up);
                    }
                }

                // Sombra só perto (regra GDD 0.2: sem sombra além de 15 m), com histerese e sem lixo.
                if (temCam && p.malha != null)
                {
                    float distQuad = (p.raiz.position - posCam).sqrMagnitude;
                    if (!p.sombraAtiva && distQuad < DistanciaSombraLigarQuad)
                    {
                        p.sombraAtiva = true;
                        p.malha.shadowCastingMode = ShadowCastingMode.On;
                    }
                    else if (p.sombraAtiva && distQuad > DistanciaSombraDesligarQuad)
                    {
                        p.sombraAtiva = false;
                        p.malha.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        // ---------- 5a: Ciclo de carregamento aditivo da IlhaTeste ----------

        private IEnumerator CicloIlhaAditiva()
        {
            // Aguarda o aquecimento inicial (alinhado ao MedidorDesempenho).
            float espera = EsperaInicialSegundos;
            while (espera > 0f)
            {
                espera -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Ciclo 0 = AQUECIMENTO (revisão do Codex, GDD 0.2): carrega e descarrega uma vez sem contar,
            // para compilar as variantes de shader e trazer os dados antes das medições.
            for (int ciclo = 0; ciclo <= TotalCiclosIlha; ciclo++)
            {
                bool aquecimento = ciclo == 0;
                if (!aquecimento)
                {
                    // Um perfil por ciclo inteiro (1 = Baixo, 2 = Médio, 3 = Alto, 4 = Alto de novo).
                    if (ciclo <= OrdemPerfis.Length) AplicarProximoPerfil();
                    float assentar = 2f;
                    while (assentar > 0f) { assentar -= Time.unscaledDeltaTime; yield return null; }
                }
                float inicioCiclo = Time.realtimeSinceStartup;

                // 1) Carregamento aditivo assíncrono.
                piorQuadroMs = 0f;
                monitorarPiorQuadro = true;
                long marcaCarregar = Stopwatch.GetTimestamp();

                AsyncOperation opCarregar = SceneManager.LoadSceneAsync(NomeCenaIlha, LoadSceneMode.Additive);
                if (opCarregar == null)
                {
                    monitorarPiorQuadro = false;
                    Debug.LogError("[E1c] Falha ao carregar cena aditiva '" + NomeCenaIlha + "'. Ela está incluída no build?");
                    yield break;
                }

                while (!opCarregar.isDone) yield return null;
                double carregarMs = DecorridoMs(marcaCarregar);

                // 2) Posicionamento pela origem flutuante + registro + ativação em lotes por quadro.
                Scene cenaIlha = SceneManager.GetSceneByName(NomeCenaIlha);
                raizesCena.Clear();
                if (cenaIlha.IsValid()) cenaIlha.GetRootGameObjects(raizesCena);

                Transform raiz = EncontrarRaizIlha(raizesCena);
                double ativarCpuMs = 0d;

                if (raiz != null)
                {
                    long marcaPreparo = Stopwatch.GetTimestamp();

                    // Posição a ~60 m à frente da jangada/câmera, calculada pela origem atual.
                    Vector3 posAlvo = CalcularPosicaoIlha();
                    OrigemFlutuante.Origem.ParaAbsoluta(posAlvo, out double absX, out double absZ);
                    raiz.position = OrigemFlutuante.Origem.ParaUnity(absX, absZ, 0f);

                    filhosIlha.Clear();
                    int totalFilhos = raiz.childCount;
                    for (int i = 0; i < totalFilhos; i++)
                    {
                        GameObject filho = raiz.GetChild(i).gameObject;
                        if (filho.activeSelf) filho.SetActive(false);
                        filhosIlha.Add(filho);
                    }

                    raiz.gameObject.SetActive(true);
                    OrigemFlutuante.RegistrarRaiz(raiz);
                    raizIlhaAtiva = raiz;
                    ativarCpuMs += DecorridoMs(marcaPreparo);

                    // Liga os objetos da ilha em lotes por quadro (evita pico único de ativação).
                    int indice = 0;
                    while (indice < filhosIlha.Count)
                    {
                        yield return null;
                        long marcaLote = Stopwatch.GetTimestamp();
                        int fim = Mathf.Min(indice + ObjetosPorLote, filhosIlha.Count);
                        for (; indice < fim; indice++)
                        {
                            GameObject filho = filhosIlha[indice];
                            if (filho != null) filho.SetActive(true);
                        }
                        if (indice >= filhosIlha.Count) Physics.SyncTransforms();
                        ativarCpuMs += DecorridoMs(marcaLote);
                    }

                    // Aguarda um quadro para o Update medir também o tempo do último lote + primeira renderização completa.
                    yield return null;
                }
                else
                {
                    Debug.LogError("[E1c] Raiz da cena '" + NomeCenaIlha + "' não encontrada.");
                }

                monitorarPiorQuadro = false;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[E1c] {4} carregar={0:0.0} ms ativar={1:0.0} ms pior_quadro={2:0.0} ms mem_mb={3:0.0} perfil={5}",
                    carregarMs, ativarCpuMs, piorQuadroMs, MemoriaMb(),
                    aquecimento ? "aquecimento" : "ciclo=" + ciclo,
                    indicePerfil >= 0 && nomesPerfis != null ? nomesPerfis[QualitySettings.GetQualityLevel()] : "-"));

                // 3) Mantém a ilha ativa por ~10 s.
                float esperaAtiva = EsperaIlhaCarregadaSegundos;
                while (esperaAtiva > 0f)
                {
                    esperaAtiva -= Time.unscaledDeltaTime;
                    yield return null;
                }

                // 4) Remove a raiz da OrigemFlutuante ANTES de descarregar a cena (sem UnloadUnusedAssets).
                if (raizIlhaAtiva != null)
                {
                    OrigemFlutuante.RemoverRaiz(raizIlhaAtiva);
                    raizIlhaAtiva = null;
                }
                filhosIlha.Clear();

                if (cenaIlha.IsValid() && cenaIlha.isLoaded)
                {
                    AsyncOperation opDescarregar = SceneManager.UnloadSceneAsync(cenaIlha);
                    if (opDescarregar != null)
                    {
                        while (!opDescarregar.isDone) yield return null;
                    }
                }

                yield return null;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[E1c] descarregada ciclo={0}/{1} mem_mb={2:0.0}",
                    ciclo, TotalCiclosIlha, MemoriaMb()));

                // 5) Aguarda o restante para fechar ~25 s até o próximo carregamento.
                if (ciclo < TotalCiclosIlha)
                {
                    float restante = IntervaloCicloIlhaSegundos - (Time.realtimeSinceStartup - inicioCiclo);
                    while (restante > 0f)
                    {
                        restante -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[E1c] ciclos_concluidos={0} mem_mb={1:0.0}",
                TotalCiclosIlha, MemoriaMb()));
        }

        private Vector3 CalcularPosicaoIlha()
        {
            Vector3 centro = jangada != null ? jangada.CentroMundo : Vector3.zero;
            Vector3 frente = cameraAtual != null
                ? cameraAtual.transform.forward
                : (jangada != null ? jangada.transform.forward : Vector3.forward);
            frente.y = 0f;
            if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
            frente.Normalize();

            Vector3 direita = new Vector3(frente.z, 0f, -frente.x);
            Vector3 alvo = centro + frente * DistanciaIlhaMetros + direita * DeslocamentoLateralIlhaMetros;
            alvo.y = 0f;
            return alvo;
        }

        private static Transform EncontrarRaizIlha(List<GameObject> raizes)
        {
            for (int i = 0; i < raizes.Count; i++)
            {
                if (raizes[i] != null && raizes[i].name == "Raiz IlhaTeste")
                    return raizes[i].transform;
            }
            return raizes.Count > 0 && raizes[0] != null ? raizes[0].transform : null;
        }

        private static double DecorridoMs(long inicioTicks)
        {
            return (Stopwatch.GetTimestamp() - inicioTicks) * 1000d / Stopwatch.Frequency;
        }

        private static float MemoriaMb()
        {
            return Profiler.GetTotalAllocatedMemoryLong() / Megabyte;
        }
#endif
    }
}
