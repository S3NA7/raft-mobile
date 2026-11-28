using Jogo.Audio;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Canhão de bordo do navio pirata (E9, GDD 11.2): usa <see cref="LogicaCanhaoPirata"/> para avisar
    /// por 2 s (fumaça no cano + anel vermelho do pool onde vai cair + áudio de pavio) antes de lançar
    /// a bala em arco (<see cref="BalaCanhaoPirata"/>). Às vezes erra de propósito para o combate ser justo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CanhaoPirata : MonoBehaviour
    {
        [SerializeField] private PontoFracoNavio pontoFraco;
        [SerializeField] private Transform boca;
        [Tooltip("-1 = bombordo (-X do navio), +1 = estibordo (+X do navio).")]
        [SerializeField] private int lado = 1;

        private NavioPirataDefinicao definicao;
        private LogicaCanhaoPirata logica;
        private AnelImpactoNavio anelAtivo;
        private bool inicializado;

        public PontoFracoNavio PontoFraco => pontoFraco;
        public int Lado => lado;
        public bool Vivo => pontoFraco == null || pontoFraco.Vivo;

        public void ConfigurarPrefab(PontoFracoNavio novoPonto, Transform novaBoca, int novoLado)
        {
            pontoFraco = novoPonto;
            boca = novaBoca;
            lado = novoLado >= 0 ? 1 : -1;
        }

        public void Inicializar(NavioPirataDefinicao novaDefinicao, float atrasoInicial)
        {
            SoltarAnel();
            definicao = novaDefinicao != null ? novaDefinicao : NavioPirataDefinicao.Tier1;
            logica = new LogicaCanhaoPirata(definicao.intervaloTiro, definicao.tempoAvisoTiro, atrasoInicial);
            inicializado = true;
        }

        public void CancelarAviso() => SoltarAnel();

        /// <summary>Atualizado pelo <see cref="NavioPirata"/> no Update (sem alocação).</summary>
        public void AtualizarCombate(float dt, bool navioPodeAtirar, Jangada jangada, Transform jogador)
        {
            if (!inicializado || definicao == null) return;

            bool podeAtirar = navioPodeAtirar
                && Vivo
                && boca != null
                && jangada != null
                && jangada.Dados.celulas.Count > 0
                && AlvoNoArcoDeTiro(jangada.CentroMundo, definicao.distanciaCombate * 2.15f);

            FaseCanhao anterior = logica.Fase;
            FaseCanhao fase = logica.Avancar(dt, podeAtirar);
            float duracaoTotal = definicao.tempoAvisoTiro + definicao.tempoVooBala;
            float fracaoAviso = duracaoTotal > 0.01f ? definicao.tempoAvisoTiro / duracaoTotal : 0.5f;

            if (fase == FaseCanhao.Avisando)
            {
                if (anterior != FaseCanhao.Avisando) IniciarAviso(jangada, jogador);
                if (anelAtivo != null) anelAtivo.Atualizar(logica.ProgressoAviso * fracaoAviso);
            }
            else if (fase == FaseCanhao.Disparou)
            {
                Disparar(jangada, fracaoAviso);
            }
            else if (anelAtivo != null)
            {
                SoltarAnel();
            }
        }

        private bool AlvoNoArcoDeTiro(Vector3 alvoMundo, float alcanceMaximo)
        {
            Vector3 paraAlvo = alvoMundo - boca.position;
            paraAlvo.y = 0f;
            float distQuad = paraAlvo.sqrMagnitude;
            if (distQuad < 16f || distQuad > alcanceMaximo * alcanceMaximo) return false;

            Vector3 frente = boca.forward;
            frente.y = 0f;
            if (frente.sqrMagnitude < 1e-4f) return false;
            return Vector3.Dot(frente.normalized, paraAlvo / Mathf.Sqrt(distQuad)) > 0.25f;
        }

        private void IniciarAviso(Jangada jangada, Transform jogador)
        {
            SoltarAnel();
            anelAtivo = PoolPiratas.PegarAnel();
            if (anelAtivo != null)
                EscolherAlvo(anelAtivo, jangada, jogador);

            PoolPiratas.EmitirFumaca(boca.position);
            SistemaAudio.Tocar("canhao_pavio", boca.position);
        }

        private void EscolherAlvo(AnelImpactoNavio anel, Jangada jangada, Transform jogador)
        {
            var celulas = jangada.Dados.celulas;
            bool errar = Random.value < definicao.chanceErroProposital;

            if (errar && Random.value < 0.45f)
            {
                // Erro proposital caindo na água ao lado da jangada (visual dramático e justo).
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float raio = Mathf.Max(2.2f, jangada.Limites.size.magnitude * 0.55f + Random.Range(1.0f, definicao.raioErroProposital));
                Vector3 centro = jangada.CentroMundo;
                Vector3 pontoAgua = centro + new Vector3(Mathf.Cos(ang) * raio, 0f, Mathf.Sin(ang) * raio);
                anel.MirarNaAgua(pontoAgua, definicao.raioDanoBala);
                return;
            }

            Vector2Int escolhida;
            if (!errar && jogador != null)
            {
                // Mira perto do jogador (mas não exatamente travada se ele se mover durante os 2 s).
                escolhida = CelulaMaisProxima(jangada, jogador.position);
            }
            else
            {
                // Peça aleatória da jangada (evita mirar sempre no jogador).
                CelulaJangada c = celulas[Random.Range(0, celulas.Count)];
                escolhida = new Vector2Int(c.x, c.z);
            }

            anel.MirarNaJangada(jangada, escolhida, definicao.raioDanoBala);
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

        private void Disparar(Jangada jangada, float fracaoAviso)
        {
            Vector3 destino;
            if (anelAtivo != null)
            {
                anelAtivo.Atualizar(fracaoAviso);
                destino = anelAtivo.PosicaoAlvo;
                // O anel continua preenchendo durante o voo da bala e volta sozinho ao pool no impacto.
                anelAtivo.IniciarVoo(definicao.tempoVooBala, fracaoAviso, destino);
                anelAtivo = null;
            }
            else
            {
                destino = jangada != null ? jangada.CentroMundo : boca.position + boca.forward * 25f;
            }

            BalaCanhaoPirata bala = PoolPiratas.PegarBala();
            if (bala != null)
            {
                bala.Disparar(
                    boca.position,
                    destino,
                    definicao.tempoVooBala,
                    definicao.gravidadeBala,
                    definicao.danoBalaJangada,
                    definicao.danoBalaJogador,
                    definicao.raioDanoBala);
            }

            PoolPiratas.EmitirFumaca(boca.position);
            SistemaAudio.Tocar("canhao_tiro", boca.position);
        }

        private void SoltarAnel()
        {
            if (anelAtivo == null) return;
            PoolPiratas.DevolverAnel(anelAtivo);
            anelAtivo = null;
        }

        private void OnDisable() => SoltarAnel();
    }
}
