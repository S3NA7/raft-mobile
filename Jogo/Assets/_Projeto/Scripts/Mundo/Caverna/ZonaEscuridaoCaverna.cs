using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Volume interno da Ilha Caverna (E8, GDD 0.2 e 7.2): detecta quando o jogador entra no salão escuro
    /// e expõe um fator suave (0..1) + cores/neblina para o <see cref="CicloDia"/> consumir depois.
    /// Enquanto o <see cref="CicloDia"/> não assumir (<see cref="GerenciadoPeloCicloDia"/> == false),
    /// aplica o escurecimento no <see cref="LateUpdate"/> (ordem 95, logo depois do CicloDia na 90)
    /// para que o interior já fique escuro, destacando cristais emissivos e a <see cref="LuzTocha"/>.
    /// Zero alocação de memória por quadro e imune à <see cref="OrigemFlutuante"/>.
    /// </summary>
    [DefaultExecutionOrder(95)]
    [RequireComponent(typeof(BoxCollider))]
    public class ZonaEscuridaoCaverna : MonoBehaviour
    {
        [Tooltip("Cor da luz ambiente no fundo da caverna (azul-ardósia escuro).")]
        [SerializeField] private Color corAmbienteEscuro = new Color(0.032f, 0.046f, 0.072f, 1f);

        [Tooltip("Cor da neblina interna da caverna.")]
        [SerializeField] private Color corNeblinaEscura = new Color(0.022f, 0.034f, 0.056f, 1f);

        [Min(0f)]
        [SerializeField] private float neblinaInicio = 5f;

        [Min(2f)]
        [SerializeField] private float neblinaFim = 36f;

        [Tooltip("Quanto da luz direcional (sol/lua) é cortada dentro da caverna (0..1).")]
        [Range(0f, 1f)]
        [SerializeField] private float corteSol = 0.94f;

        [Tooltip("Velocidade de transição (por segundo) ao entrar e sair da boca da caverna.")]
        [Min(0.1f)]
        [SerializeField] private float velocidadeTransicao = 3.5f;

        [Tooltip("Distância (m) a partir da face Sul (-Z) da caixa ao longo da qual a escuridão sobe de 0 até 1.")]
        [Min(0f)]
        [SerializeField] private float distanciaTransicaoEntrada = 4.0f;

        private static readonly List<ZonaEscuridaoCaverna> zonasAtivas = new List<ZonaEscuridaoCaverna>(2);
        private static ZonaEscuridaoCaverna zonaDominante;
        private static float fatorEscuridao;
        private static Light luzDirecionalCache;
        private static Transform observadorCache;

        /// <summary>
        /// O <see cref="CicloDia"/> pode ligar esta flag para ler <see cref="ObterAmbienteEscuro"/>
        /// diretamente durante sua própria atualização, evitando escrita dupla em RenderSettings.
        /// </summary>
        public static bool GerenciadoPeloCicloDia { get; set; }

        /// <summary>Fator suave de escuridão interna (0 = fora da caverna, 1 = totalmente dentro).</summary>
        public static float FatorEscuridao => fatorEscuridao;

        /// <summary>Verdadeiro quando o jogador está sob o teto escuro da caverna.</summary>
        public static bool DentroDaCaverna => fatorEscuridao > 0.01f;

        private BoxCollider caixa;
        private bool dentroLocal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            zonasAtivas.Clear();
            zonaDominante = null;
            fatorEscuridao = 0f;
            luzDirecionalCache = null;
            observadorCache = null;
            GerenciadoPeloCicloDia = false;
        }

        /// <summary>
        /// API para o <see cref="CicloDia"/> (mesmo contrato de <see cref="SistemaIlhas.MisturaAmbiente"/>):
        /// retorna true quando há escurecimento ativo da caverna.
        /// </summary>
        public static bool ObterAmbienteEscuro(
            out Color corAmbiente,
            out Color corNeblina,
            out float inicioNeblina,
            out float fimNeblina,
            out float multiplicadorSol,
            out float fator)
        {
            if (fatorEscuridao <= 0.001f || zonaDominante == null)
            {
                corAmbiente = default;
                corNeblina = default;
                inicioNeblina = 0f;
                fimNeblina = 0f;
                multiplicadorSol = 1f;
                fator = 0f;
                return false;
            }

            corAmbiente = zonaDominante.corAmbienteEscuro;
            corNeblina = zonaDominante.corNeblinaEscura;
            inicioNeblina = zonaDominante.neblinaInicio;
            fimNeblina = zonaDominante.neblinaFim;
            fator = fatorEscuridao;
            multiplicadorSol = 1f - fator * zonaDominante.corteSol;
            return true;
        }

        private void Awake()
        {
            caixa = GetComponent<BoxCollider>();
            if (caixa != null) caixa.isTrigger = true;
        }

        private void OnEnable()
        {
            if (!zonasAtivas.Contains(this)) zonasAtivas.Add(this);
        }

        private void OnDisable()
        {
            dentroLocal = false;
            zonasAtivas.Remove(this);
            if (zonaDominante == this) zonaDominante = zonasAtivas.Count > 0 ? zonasAtivas[0] : null;
            if (zonasAtivas.Count == 0) fatorEscuridao = 0f;
        }

        private void LateUpdate()
        {
            // Só a primeira zona ativa conduz a atualização global para não somar duas vezes.
            if (zonasAtivas.Count == 0 || zonasAtivas[0] != this) return;

            Transform obs = ObterObservador();
            ZonaEscuridaoCaverna ativaAgora = null;
            float alvo = 0f;
            if (obs != null)
            {
                Vector3 posMundo = obs.position;
                for (int i = 0; i < zonasAtivas.Count; i++)
                {
                    ZonaEscuridaoCaverna z = zonasAtivas[i];
                    float fatorLocal = z.AvaliarFatorEspacial(posMundo);
                    z.dentroLocal = fatorLocal > 0.001f;
                    if (fatorLocal > alvo)
                    {
                        alvo = fatorLocal;
                        ativaAgora = z;
                    }
                }
            }

            if (ativaAgora != null) zonaDominante = ativaAgora;

            float vel = zonaDominante != null ? zonaDominante.velocidadeTransicao : velocidadeTransicao;
            fatorEscuridao = Mathf.MoveTowards(fatorEscuridao, alvo, Time.deltaTime * vel);

            if (GerenciadoPeloCicloDia || fatorEscuridao <= 0.001f || zonaDominante == null) return;
            if (EmbaixoDagua.Submerso) return;

            AplicarEscuridaoDireta(zonaDominante, fatorEscuridao);
        }

        private float AvaliarFatorEspacial(Vector3 posMundo)
        {
            if (caixa == null) return 0f;
            Vector3 local = transform.InverseTransformPoint(posMundo) - caixa.center;
            Vector3 meio = caixa.size * 0.5f;
            if (Mathf.Abs(local.x) > meio.x
                || Mathf.Abs(local.y) > meio.y
                || local.z < -meio.z
                || local.z > meio.z)
                return 0f;

            if (distanciaTransicaoEntrada <= 0.01f) return 1f;

            // Transição suave ao longo dos primeiros metros logo depois da boca (face Sul -Z da caixa).
            float profundidadeEntrada = local.z + meio.z;
            float t = Mathf.Clamp01(profundidadeEntrada / distanciaTransicaoEntrada);
            return t * t * (3f - 2f * t);
        }

        private static Transform ObterObservador()
        {
            // Usa a câmera principal (no jogo fica na cabeça do jogador; no FotografoIlha segue a lente).
            if (observadorCache == null || !observadorCache.gameObject.activeInHierarchy)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    observadorCache = cam.transform;
                    return observadorCache;
                }
                Partida partida = Partida.Instancia;
                if (partida != null && partida.Jogador != null)
                {
                    observadorCache = partida.Jogador.transform;
                    return observadorCache;
                }
            }
            return observadorCache;
        }

        private static void AplicarEscuridaoDireta(ZonaEscuridaoCaverna zona, float f)
        {
            // CicloDia recalcula RenderSettings e sol.intensity todo quadro no Update (ordem 90).
            // Misturar aqui no LateUpdate (ordem 95) não acumula erro entre quadros.
            Color amb = zona.corAmbienteEscuro;
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, amb * 1.15f, f);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, amb, f);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, amb * 0.7f, f);

            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, zona.corNeblinaEscura, f);
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, zona.neblinaInicio, f);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, zona.neblinaFim, f);

            Light sol = ObterLuzDirecional();
            if (sol != null)
                sol.intensity *= 1f - f * zona.corteSol;
        }

        private static Light ObterLuzDirecional()
        {
            if (luzDirecionalCache != null) return luzDirecionalCache;
            if (RenderSettings.sun != null)
            {
                luzDirecionalCache = RenderSettings.sun;
                return luzDirecionalCache;
            }
            // Fallback pontual (executado no máximo uma vez quando entra na caverna).
            Light[] luzes = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < luzes.Length; i++)
            {
                if (luzes[i].type == LightType.Directional)
                {
                    luzDirecionalCache = luzes[i];
                    break;
                }
            }
            return luzDirecionalCache;
        }
    }
}
