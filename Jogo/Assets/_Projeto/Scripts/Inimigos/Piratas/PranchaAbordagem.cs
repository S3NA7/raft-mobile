using Jogo.Construcao;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Prancha de abordagem estendida quando o navio rendido encosta na jangada (E9, GDD 11.5).
    /// O botão Usar ("Atravessar") leva o jogador de forma segura entre a jangada e o convés do navio,
    /// sem risco de travar na amurada ou cair pela diferença de altura das ondas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PranchaAbordagem : MonoBehaviour
    {
        [SerializeField] private Transform pontaConves;
        [SerializeField] private Transform pontaJangada;

        private NavioPirata navio;
        private PlataformaNavio plataformaNavio;
        private int ladoAtual = 1; // +1 estibordo, -1 bombordo
        private PontoPrancha interacaoConves;
        private PontoPrancha interacaoJangada;

        public void ConfigurarPrefab(Transform conves, Transform jangada)
        {
            pontaConves = conves;
            pontaJangada = jangada;
        }

        public void Inicializar(NavioPirata dono, PlataformaNavio plataforma)
        {
            navio = dono;
            plataformaNavio = plataforma;
            GarantirPontos();
        }

        /// <summary>Posiciona a prancha no lado voltado para a jangada e a torna visível/interagível.</summary>
        public void Estender(int lado, Vector3 bordaJangadaMundo)
        {
            ladoAtual = lado >= 0 ? 1 : -1;
            GarantirPontos();

            // Apoio no convés (sobre a borda da amurada, no meio do casco).
            Vector3 apoioConvesLocal = new Vector3(ladoAtual * 2.20f, 2.30f, 0f);
            Vector3 apoioConvesMundo = transform.parent != null
                ? transform.parent.TransformPoint(apoioConvesLocal)
                : apoioConvesLocal;

            Vector3 alvoMundo = bordaJangadaMundo + Vector3.up * 0.20f;
            Vector3 direcao = alvoMundo - apoioConvesMundo;
            if (direcao.sqrMagnitude < 0.25f)
                direcao = (transform.parent != null ? transform.parent.right : Vector3.right) * ladoAtual;

            Vector3 dirNorm = direcao.normalized;
            // A malha Prancha tem 6 m ao longo de Z [-3, +3]: coloca o centro a 2,6 m da borda do navio.
            Vector3 centroMundo = apoioConvesMundo + dirNorm * 2.4f;
            transform.SetPositionAndRotation(centroMundo, Quaternion.LookRotation(dirNorm, Vector3.up));
            gameObject.SetActive(true);
        }

        public void Recolher()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        internal bool PodeAtravessar() =>
            isActiveAndEnabled && navio != null && navio.PodeSaquear && plataformaNavio != null;

        internal bool JogadorNoNavio()
        {
            IJogadorAlvo jogador = RegistroJogadores.Local;
            return plataformaNavio != null && jogador != null && jogador.Ativo
                && jogador.IdPlataforma == plataformaNavio.IdPlataforma;
        }

        internal ResultadoInteracao Atravessar()
        {
            if (!PodeAtravessar()) return ResultadoInteracao.Indisponivel;
            Partida partida = Partida.Instancia;
            IJogadorAlvo alvo = RegistroJogadores.Local;
            IJogadorLocal jogador = alvo as IJogadorLocal;
            if (partida == null || jogador == null || !alvo.Ativo || alvo.Estado != EstadoJogadorAlvo.Vivo)
                return ResultadoInteracao.Indisponivel;
            bool estaNoNavio = jogador.NaPlataforma && ReferenceEquals(jogador.Plataforma, plataformaNavio);

            if (!estaNoNavio)
            {
                // Leva direto para o interior do convés, livre da amurada.
                Vector3 chegadaLocal = new Vector3(ladoAtual * 1.50f, 1.65f, 0f);
                jogador.EntrarNaPlataforma(plataformaNavio, chegadaLocal);
                return ResultadoInteracao.Concluida;
            }

            // Volta do navio para a fundação da jangada mais próxima da ponta da prancha.
            Jangada jangada = partida.Jangada;
            if (jangada != null && jangada.Dados.celulas.Count > 0)
            {
                Vector3 referencia = pontaJangada != null ? pontaJangada.position : transform.position;
                Vector2Int celula = CelulaMaisProxima(jangada, referencia);
                IPlataforma platJangada = RegistroPlataformas.PorId(PlataformaJangada.Id);
                if (platJangada != null)
                {
                    Vector3 localJangada = jangada.PosicaoLocal(celula) + Vector3.up * 0.05f;
                    jogador.EntrarNaPlataforma(platJangada, localJangada);
                }
                else
                {
                    jogador.Teleportar(jangada.PosicaoMundo(celula) + jangada.transform.up * 0.15f, jogador.Yaw, true);
                }
                return ResultadoInteracao.Concluida;
            }

            return ResultadoInteracao.Indisponivel;
        }

        private void GarantirPontos()
        {
            if (pontaConves != null && interacaoConves == null)
            {
                if (!pontaConves.TryGetComponent(out interacaoConves))
                    interacaoConves = pontaConves.gameObject.AddComponent<PontoPrancha>();
                interacaoConves.DefinirDona(this);
            }
            if (pontaJangada != null && interacaoJangada == null)
            {
                if (!pontaJangada.TryGetComponent(out interacaoJangada))
                    interacaoJangada = pontaJangada.gameObject.AddComponent<PontoPrancha>();
                interacaoJangada.DefinirDona(this);
            }
        }

        private static Vector2Int CelulaMaisProxima(Jangada jangada, Vector3 pontoMundo)
        {
            var celulas = jangada.Dados.celulas;
            Vector2Int melhor = new Vector2Int(celulas[0].x, celulas[0].z);
            float menorQuad = float.MaxValue;
            for (int i = 0; i < celulas.Count; i++)
            {
                var coord = new Vector2Int(celulas[i].x, celulas[i].z);
                Vector3 pos = jangada.PosicaoMundo(coord);
                float dx = pos.x - pontoMundo.x;
                float dz = pos.z - pontoMundo.z;
                float q = dx * dx + dz * dz;
                if (q < menorQuad)
                {
                    menorQuad = q;
                    melhor = coord;
                }
            }
            return melhor;
        }
    }

    /// <summary>Ponto de interação numa ponta da prancha (permite alcançar tanto da jangada quanto do convés).</summary>
    public sealed class PontoPrancha : MonoBehaviour, IInteragivel
    {
        private PranchaAbordagem dona;

        public int Prioridade => 32;

        public void DefinirDona(PranchaAbordagem prancha) => dona = prancha;

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable() => RegistroInteracao.RemoverCone(this);

        public bool PodeInteragir(in ContextoInteracao contexto) => dona != null && dona.PodeAtravessar();
        public string Rotulo(in ContextoInteracao contexto) =>
            dona != null && dona.JogadorNoNavio() ? Textos.T("pirata.voltar_jangada") : Textos.T("pirata.subir_navio");
        public ResultadoInteracao Interagir(in ContextoInteracao contexto) =>
            dona != null ? dona.Atravessar() : ResultadoInteracao.Indisponivel;
    }
}
