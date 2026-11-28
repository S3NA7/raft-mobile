using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Mundo
{
    /// <summary>Recentra todas as raízes da cena ativa, inclusive objetos desligados e seus filhos.</summary>
    [DefaultExecutionOrder(100)] // LateUpdate: movimento, flutuação e jogador já terminaram.
    [DisallowMultipleComponent]
    public class OrigemFlutuante : MonoBehaviour
    {
        public static OrigemFlutuante Instancia { get; private set; }
        public static OrigemMundo Origem => origem;

        /// <summary>Deslocamento APLICADO às raízes (-D), depois da origem e da física atualizadas.</summary>
        public static event Action<Vector3> Recentrou;

        /// <summary>Permite medir o mesmo instante antes e depois da troca de coordenadas.</summary>
        public static event Action<Vector3> AntesDeRecentrar;

        /// <summary>Provas: todas as posições guardadas pelos inscritos em Recentrou já foram corrigidas.</summary>
        public static event Action<Vector3> DepoisDeRecentrar;

        private static OrigemMundo origem;
        /// <summary>Raízes de cenas aditivas (ilhas, E4) que também devem ser deslocadas (GDD 0.1).</summary>
        private static readonly List<Transform> raizesRegistradas = new List<Transform>(8);
        private static readonly int IdOrigem = Shader.PropertyToID("_OrigemMundo");
        private readonly List<GameObject> raizes = new List<GameObject>(1024);
        private readonly List<CharacterController> controladores = new List<CharacterController>(64);
        private readonly List<CharacterController> religar = new List<CharacterController>(64);
        private readonly List<LineRenderer> linhas = new List<LineRenderer>(64);
        private readonly List<TrailRenderer> rastros = new List<TrailRenderer>(32);
        private Vector3[] pontosRastro = new Vector3[256];
        private Transform jangada;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            Instancia = null;
            Recentrou = null;
            AntesDeRecentrar = null;
            DepoisDeRecentrar = null;
            raizesRegistradas.Clear();
            Restaurar(0d, 0d);
        }

        /// <summary>
        /// Registra a RAIZ de uma cena aditiva (ex.: ilha) para ela andar junto quando o mundo recentra.
        /// Só raízes de cenas que não são a ativa (as da cena ativa já andam). Quem registra posiciona a raiz
        /// pela origem atual (Origem.ParaUnity) e chama Remover antes de descarregar a cena.
        /// </summary>
        public static void RegistrarRaiz(Transform raiz)
        {
            if (raiz == null || raizesRegistradas.Contains(raiz)) return;
            if (raiz.parent != null)
            {
                Debug.LogWarning($"[OrigemFlutuante] {raiz.name} não é raiz de cena: não registrado.");
                return;
            }
            raizesRegistradas.Add(raiz);
        }

        public static void RemoverRaiz(Transform raiz) => raizesRegistradas.Remove(raiz);

        public void Configurar(Transform alvo, EstadoJogo estado)
        {
            Instancia = this;
            jangada = alvo;
            Restaurar(estado.origemMundoX, estado.origemMundoZ);
        }

        /// <summary>Carregamento: chamar antes de posicionar os objetos; não desloca a cena.</summary>
        private static void Restaurar(double x, double z)
        {
            origem.x = x;
            origem.z = z;
            EnviarOrigemParaShader();
        }

        private static void EnviarOrigemParaShader()
        {
            Shader.SetGlobalVector(IdOrigem, new Vector4((float)origem.x, 0f, (float)origem.z, 0f));
        }

        private void OnDestroy()
        {
            if (Instancia != this) return;
            Instancia = null;
            raizesRegistradas.Clear();
            Restaurar(0d, 0d); // não deixa o deslocamento da partida no mar do editor.
        }

        private void LateUpdate()
        {
            if (Instancia != this || jangada == null) return;
            Vector3 posicao = jangada.position;
            float limite = Mathf.Max(1f, Balanceamento.Atual.limiteOrigemFlutuante);
            if ((double)posicao.x * posicao.x + (double)posicao.z * posicao.z <= (double)limite * limite) return;
            Recentrar(new Vector3(-posicao.x, 0f, -posicao.z));
        }

        private void Recentrar(Vector3 deslocamento)
        {
            // A cena dona da partida continua sendo a base mesmo se uma ilha virar a cena ativa.
            Scene cena = gameObject.scene;
            AntesDeRecentrar?.Invoke(deslocamento);
            // Sobrecargas com List reutilizam memória; não usamos arrays nem buscas globais por quadro.
            cena.GetRootGameObjects(raizes);
            // Raízes registradas de outras cenas (aditivas). As da cena ativa já estão na lista.
            for (int i = raizesRegistradas.Count - 1; i >= 0; i--)
            {
                Transform extra = raizesRegistradas[i];
                if (extra == null) { raizesRegistradas.RemoveAt(i); continue; }
                // Uma raiz registrada pode ter sido anexada a outra hierarquia desde o registro.
                // Nesse caso a raiz superior já a desloca: nunca mover o mesmo objeto duas vezes.
                if (extra.parent == null && extra.gameObject.scene != cena) raizes.Add(extra.gameObject);
            }
            religar.Clear();
            try
            {
                for (int i = 0; i < raizes.Count; i++)
                {
                    raizes[i].GetComponentsInChildren(true, controladores);
                    for (int j = 0; j < controladores.Count; j++)
                    {
                        CharacterController controlador = controladores[j];
                        if (!controlador.enabled) continue;
                        religar.Add(controlador);
                        controlador.enabled = false;
                    }
                }

                for (int i = 0; i < raizes.Count; i++)
                {
                    GameObject raiz = raizes[i];
                    raiz.transform.position += deslocamento;
                    // Cordas em espaço de mundo não acompanham o Transform automaticamente.
                    raiz.GetComponentsInChildren(true, linhas);
                    for (int j = 0; j < linhas.Count; j++)
                    {
                        LineRenderer linha = linhas[j];
                        if (!linha.useWorldSpace) continue;
                        for (int k = 0; k < linha.positionCount; k++)
                            linha.SetPosition(k, linha.GetPosition(k) + deslocamento);
                    }
                    // TrailRenderer guarda o histórico em coordenadas mundiais (sinalizador/balas).
                    raiz.GetComponentsInChildren(true, rastros);
                    for (int j = 0; j < rastros.Count; j++)
                    {
                        TrailRenderer rastro = rastros[j];
                        if (rastro.positionCount > pontosRastro.Length)
                            Array.Resize(ref pontosRastro, Mathf.NextPowerOfTwo(rastro.positionCount));
                        int quantidade = rastro.GetPositions(pontosRastro);
                        for (int k = 0; k < quantidade; k++)
                            rastro.SetPosition(k, pontosRastro[k] + deslocamento);
                    }
                }
                origem.Acumular(deslocamento);
                EnviarOrigemParaShader();
            }
            finally
            {
                // Um controlador já desligado (jogador na jangada) deve continuar desligado.
                for (int i = 0; i < religar.Count; i++)
                    if (religar[i] != null) religar[i].enabled = true;
                Physics.SyncTransforms();
            }
            Recentrou?.Invoke(deslocamento);
            DepoisDeRecentrar?.Invoke(deslocamento);
        }
    }
}
