using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Progressao
{
    /// <summary>
    /// Sistema de progressão em cena (E2, GDD seção 5): liga <see cref="LogicaProgressao"/> aos
    /// eventos da <see cref="Partida"/> e expõe a API pública usada por puzzles, combate, ilhas e HUD.
    /// É criado automaticamente quando há uma <see cref="Partida"/> ativa na cena.
    /// </summary>
    [DefaultExecutionOrder(-150)] // depois do Awake da Partida (-200), antes do Start da HUD
    public class SistemaProgressao : MonoBehaviour
    {
        public static SistemaProgressao Instancia { get; private set; }

        [SerializeField] private ConfigProgressao configuracao;

        private LogicaProgressao logica;
        private Partida partidaLigada;
        private int ultimoItensColetados;
        private readonly List<DesbloqueioNivel> desbloqueiosRecentes = new List<DesbloqueioNivel>(4);

        private static bool cenaEscutada;

        /// <summary>Nível atual do jogador (1 a 20).</summary>
        public int Nivel => logica != null ? logica.Nivel : 1;

        /// <summary>XP acumulado no nível atual.</summary>
        public int XP => logica != null ? logica.XP : 0;

        /// <summary>XP necessário para o próximo nível (0 se já está no máximo).</summary>
        public int XPProximoNivel => logica != null ? logica.XPProximoNivel : 0;

        /// <summary>Fração de progresso no nível atual (0 a 1).</summary>
        public float FracaoNivel => logica != null ? logica.FracaoNivel : 0f;

        /// <summary>Nível máximo configurado.</summary>
        public int NivelMaximo => logica != null ? logica.NivelMaximo : ConfigProgressao.Atual.nivelMaximo;

        /// <summary>Configuração em uso.</summary>
        public ConfigProgressao Config => logica != null ? logica.Config : (configuracao != null ? configuracao : ConfigProgressao.Atual);

        /// <summary>Desbloqueios liberados na última subida de nível (reaproveitado, não guardar referência).</summary>
        public IReadOnlyList<DesbloqueioNivel> UltimosDesbloqueios => desbloqueiosRecentes;

        /// <summary>Disparado quando o jogador sobe de nível (novo nível).</summary>
        public event Action<int> NivelSubiu;

        /// <summary>Disparado quando o jogador ganha XP efetivo (fonte, xp concedido).</summary>
        public event Action<string, int> XPGanho;

        /// <summary>Disparado para cada marco liberado ao subir de nível.</summary>
        public event Action<DesbloqueioNivel> Desbloqueado;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            if (cenaEscutada)
            {
                SceneManager.sceneLoaded -= AoCarregarCena;
                cenaEscutada = false;
            }
            Instancia = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InicializarNaAbertura()
        {
            if (!cenaEscutada)
            {
                SceneManager.sceneLoaded += AoCarregarCena;
                cenaEscutada = true;
            }
            Garantir();
        }

        private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
        {
            if (modo == LoadSceneMode.Single) Garantir();
        }

        /// <summary>Cria o sistema na cena ativa se já houver uma <see cref="Partida"/> e ainda não existir instância.</summary>
        public static SistemaProgressao Garantir()
        {
            if (Instancia != null) return Instancia;
            Partida partida = Partida.Instancia;
            if (partida == null) return null;

            SistemaProgressao existente = FindAnyObjectByType<SistemaProgressao>();
            if (existente != null)
            {
                existente.VincularSePreciso();
                return existente;
            }

            var objeto = new GameObject("SistemaProgressao");
            SistemaProgressao novo = objeto.AddComponent<SistemaProgressao>();
            novo.VincularSePreciso();
            return novo;
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this)
            {
                Destroy(gameObject);
                return;
            }
            Instancia = this;
            VincularSePreciso();
        }

        private void Start() => VincularSePreciso();

        private void OnDestroy()
        {
            DesvincularPartida();
            if (Instancia == this) Instancia = null;
        }

        /// <summary>
        /// API pública fixa (usada por puzzles, combate, ilhas e eventos): concede XP de uma fonte.
        /// Quando <paramref name="idUnico"/> não é nulo/vazio, só premia uma única vez por id.
        /// </summary>
        public void GanharXP(string fonte, int xp, string idUnico = null)
        {
            VincularSePreciso();
            if (logica == null || xp <= 0) return;

            double tempoDeJogo = partidaLigada != null && partidaLigada.Estado != null
                ? partidaLigada.Estado.tempoDeJogo
                : Time.timeAsDouble;

            ResultadoGanhoXP resultado = logica.GanharXP(fonte, xp, tempoDeJogo, idUnico, desbloqueiosRecentes);
            if (resultado.xpConcedido <= 0) return;

            XPGanho?.Invoke(fonte, resultado.xpConcedido);

            if (!resultado.SubiuDeNivel) return;

            Vector3 posicaoAudio = partidaLigada != null && partidaLigada.Jogador != null
                ? partidaLigada.Jogador.transform.position
                : Vector3.zero;
            SistemaAudio.Tocar("nivel_subiu", posicaoAudio);

            if (desbloqueiosRecentes.Count > 0)
            {
                SistemaAudio.Tocar("desbloqueio", posicaoAudio);
                for (int i = 0; i < desbloqueiosRecentes.Count; i++)
                    Desbloqueado?.Invoke(desbloqueiosRecentes[i]);
            }

            NivelSubiu?.Invoke(resultado.nivelAtual);
        }

        /// <summary>Atalho para conceder o XP padrão configurado em <see cref="ConfigProgressao"/> para a fonte.</summary>
        public void GanharXPPadrao(string fonte, string idUnico = null)
        {
            int xp = Config.XPPadrao(fonte);
            if (xp > 0) GanharXP(fonte, xp, idUnico);
        }

        /// <summary>Retorna true se o id de marco/desbloqueio já foi liberado.</summary>
        public bool EstaDesbloqueado(string id)
        {
            VincularSePreciso();
            return logica != null && logica.Desbloqueado(id);
        }

        /// <summary>Preenche a lista de destino com os desbloqueios de um nível específico.</summary>
        public void DesbloqueiosDoNivel(int nivel, List<DesbloqueioNivel> destino)
        {
            VincularSePreciso();
            if (logica != null) logica.DesbloqueiosDoNivel(nivel, destino);
            else destino?.Clear();
        }

        private void VincularSePreciso()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Estado == null) return;
            if (partidaLigada == partida && logica != null) return;

            DesvincularPartida();

            if (partida.Estado.progressao == null)
                partida.Estado.progressao = new DadosProgressao();

            ConfigProgressao cfg = configuracao != null ? configuracao : ConfigProgressao.Atual;
            logica = new LogicaProgressao(cfg, partida.Estado.progressao);
            partidaLigada = partida;
            ultimoItensColetados = partida.Estado.itensColetados;

            partidaLigada.Coletou += AoColetar;
            partidaLigada.Eventos.Fabricou += AoFabricar;
        }

        private void DesvincularPartida()
        {
            if (partidaLigada == null) return;
            partidaLigada.Coletou -= AoColetar;
            partidaLigada.Eventos.Fabricou -= AoFabricar;
            partidaLigada = null;
        }

        private void AoColetar(string id, int quantidade)
        {
            if (partidaLigada == null || partidaLigada.Estado == null || quantidade <= 0) return;

            // Peixe pescado entra por PescaJogador -> Partida.Dar("peixe_cru", 1).
            if (string.Equals(id, "peixe_cru", StringComparison.Ordinal))
            {
                ultimoItensColetados = partidaLigada.Estado.itensColetados;
                int xpPesca = Config.XPPadrao(FontesXP.Pesca) * quantidade;
                if (xpPesca > 0) GanharXP(FontesXP.Pesca, xpPesca);
                return;
            }

            // Itens puxados pelo gancho/rede (e recursos pegos via Partida.Coletar) sobem Estado.itensColetados.
            // Assim, fabricar ou recolher copo/comida de estações (que chamam só Dar) não conta como gancho,
            // e abrir um barril conta como 1 item coletado em vez de vários.
            int atual = partidaLigada.Estado.itensColetados;
            if (atual > ultimoItensColetados)
            {
                int delta = atual - ultimoItensColetados;
                ultimoItensColetados = atual;
                int xpGancho = Config.XPPadrao(FontesXP.Gancho) * delta;
                if (xpGancho > 0) GanharXP(FontesXP.Gancho, xpGancho);
            }
        }

        private void AoFabricar(string idResultado)
        {
            if (string.IsNullOrEmpty(idResultado)) return;
            int xpFabricar = Config.XPPadrao(FontesXP.Fabricar);
            if (xpFabricar > 0) GanharXP(FontesXP.Fabricar, xpFabricar, idResultado);
        }
    }
}
