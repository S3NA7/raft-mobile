using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Construcao;
using Jogo.Itens;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Combate
{
    [DefaultExecutionOrder(75)]
    public sealed class Arma : MonoBehaviour
    {
        private sealed class EstadoArma
        {
            public ArmaDefinicao definicao;
            public ControleCadencia cadencia;
        }
        private readonly Dictionary<string, EstadoArma> armas = new Dictionary<string, EstadoArma>();
        private readonly Dictionary<GameObject, Projetil> projeteis = new Dictionary<GameObject, Projetil>();
        private readonly Dictionary<GameObject, EfeitoImpacto> impactos = new Dictionary<GameObject, EfeitoImpacto>();
        private readonly PoolObjetos pool = new PoolObjetos("Pool combate");
        private readonly PoolObjetos poolImpactos = new PoolObjetos("Pool impactos combate");
        private readonly VibracaoCombate vibracao = new VibracaoCombate();
        public MiraAssistida Consulta { get; } = new MiraAssistida();
        private FerramentasJogador ferramentas;
        private IJogadorLocal jogador;
        private ConstrutorJogador construtor;
        private AnimacaoMao mao;
        private ControleCargaTiro carga;
        private string selecionada;
        private Transform canoSinalizador, visualSinalizador;
        private bool pronta;
        private float pesoAssistencia = 1f;
        public CanhaoJangada Canhao { get; private set; }
        public float Carga => carga.CargaNormalizada;
        [Range(0f, 1f)] public float forcaAssistencia = 1f;
        public event Action<AlvoCombate> Acertou;

        private void Awake()
        {
            ferramentas = GetComponent<FerramentasJogador>();
            jogador = GetComponent<IJogadorLocal>();
            construtor = GetComponent<ConstrutorJogador>();
            mao = GetComponentInChildren<AnimacaoMao>(true);
        }
        private void Start()
        {
            var config = ConfiguracaoCombate.Atual;
            if (config == null) { Debug.LogError("[E6] Execute MontarCombate.Montar antes de jogar."); return; }
            vibracao.Inicializar();
            foreach (var d in config.armas)
            {
                if (d == null || string.IsNullOrEmpty(d.itemId) || armas.ContainsKey(d.itemId)) continue;
                armas.Add(d.itemId, new EstadoArma { definicao = d });
                if (d.prefabProjetil == null) continue;
                for (int i = 0; i < d.quantidadePool; i++)
                {
                    var p = Instantiate(d.prefabProjetil);
                    projeteis.Add(p.gameObject, p); pool.Devolver(d.itemId, p.gameObject);
                }
            }
            if (config.prefabImpacto != null)
                for (int i = 0; i < config.impactosNoPool; i++)
                {
                    var p = Instantiate(config.prefabImpacto);
                    impactos.Add(p.gameObject, p); poolImpactos.Devolver("impacto", p.gameObject);
                }
            canoSinalizador = ferramentas != null ? ferramentas.PontoDaFerramenta("pistola_sinalizadora", "Cano") : null;
            visualSinalizador = ferramentas != null ? ferramentas.PontoDaFerramenta("pistola_sinalizadora") : null;
            pronta = true;
#if UNITY_EDITOR || JOGO_TESTE
            gameObject.AddComponent<DepuracaoCombate>();
#endif
        }
        public void Cancelar() => carga.Cancelar();
        public void SairDoCanhao()
        {
            Canhao = null; Cancelar(); Entrada.CancelarAcaoPrincipal();
        }
        public void Assumir(CanhaoJangada canhao)
        {
            ferramentas.CancelarAcao(); Canhao = canhao;
        }
        private void OnDisable() => SairDoCanhao();
        private void OnDestroy()
        {
            vibracao.Dispose();
            // A raiz do pool pertence à cena; remove também os tiros ativos se o jogador sair antes dela.
            foreach (var par in projeteis) if (par.Key != null) Destroy(par.Key);
            foreach (var par in impactos) if (par.Key != null) Destroy(par.Key);
        }
        private void Update()
        {
            if (!pronta || jogador == null || jogador.Cabeca == null || ferramentas == null) return;
            var partida = Partida.Instancia;
            if (partida == null || partida.Estado == null) return;
            if (Entrada.AcaoBloqueada || (construtor != null && construtor.Ativo) || partida.Estado.vida <= 0f)
            { Cancelar(); pesoAssistencia = 1f; if (Canhao != null) SairDoCanhao(); return; }
            var config = ConfiguracaoCombate.Atual;
            pesoAssistencia = LogicaMiraAssistida.SuavizarPesoAssistencia(pesoAssistencia,
                Entrada.Olhar.magnitude, Time.deltaTime, config.velocidadeOlharReduzAssistencia,
                config.assistenciaMinimaArrasto, config.suavizacaoAssistencia);
            if (Canhao != null)
            {
                if (!Canhao.PodeOperar(RegistroJogadores.Local)) { SairDoCanhao(); return; }
                Canhao.Mirar(jogador.Cabeca.forward);
                if (Entrada.AcaoPrincipalApertou && armas.TryGetValue("canhao", out var canhao))
                    Disparar(canhao, Canhao.Cano.position, Canhao.Cano.forward, 1f, Canhao.transform);
                return;
            }
            string id = ferramentas.Selecionada;
            if (selecionada != id) { Cancelar(); selecionada = id; }
            if (ferramentas.Acao == AcaoPrincipal.Sinalizador)
            {
                if (Entrada.AcaoPrincipalApertou)
                {
                    Vector3 boca = canoSinalizador != null ? canoSinalizador.position : visualSinalizador != null
                        ? visualSinalizador.TransformPoint(ConfiguracaoCombate.Atual.bocaSinalizadorLocal) : jogador.Cabeca.position;
                    Jogo.Eventos.Sinalizador.TentarDisparar(partida, boca, jogador.Cabeca.forward);
                }
                return;
            }
            if (!armas.TryGetValue(id, out var estado)) return;
            var d = estado.definicao;
            if (ferramentas.Acao == AcaoPrincipal.CorpoACorpo && (Entrada.AcaoPrincipalApertou || Entrada.Atacar))
            {
                if (!estado.cadencia.TentarDisparar(Time.timeAsDouble, d.cadencia)) return;
                mao?.Golpear();
                Vector3 origem = jogador.Cabeca.position;
                Vector3 direcao = Consulta.Corrigir(origem, jogador.Cabeca.forward, d, transform, forcaAssistencia * pesoAssistencia);
                var alvo = Consulta.Escolher(origem, direcao, d.alcance, d.coneGolpe, Faccao.Jogador, transform, true);
                Vector3 ponto = alvo != null ? alvo.Centro : origem + direcao * d.alcance;
                // O efeito do golpe nasce na superfície visível, não escondido no centro do corpo.
                if (alvo != null && Consulta.PrimeiroAcerto(origem, ponto, transform, out var atingido, out var superficie)
                    && atingido == alvo) ponto = superficie;
                bool acertou = AplicarImpacto(alvo, d, ponto, direcao);
                if (acertou) mao?.Recuar(TipoArma.CorpoACorpo);
                SensacaoCamera.TremerGolpe(acertou);
                if (!acertou) SistemaAudio.Tocar(d.audioErro, origem);
                else Partida.Instancia.GastarUso(d.itemId); // golpe no ar não gasta
            }
            else if (ferramentas.Acao == AcaoPrincipal.Distancia)
            {
                if (Entrada.AcaoPrincipalApertou && estado.cadencia.PodeDisparar(Time.timeAsDouble)) carga.Iniciar();
                carga.Atualizar(Time.deltaTime, d.cargaCompleta);
                if (Entrada.AcaoPrincipalSoltou && carga.Soltar(d.cargaMinima, out float intensidade))
                    Disparar(estado, jogador.Cabeca.position, jogador.Cabeca.forward, intensidade, transform);
                else if (!Entrada.AcaoPrincipalSegurando && !Entrada.AcaoPrincipalSoltou) Cancelar();
            }
        }
        private void Disparar(EstadoArma estado, Vector3 origem, Vector3 direcao, float intensidade, Transform emissor)
        {
            var d = estado.definicao;
            if (!estado.cadencia.PodeDisparar(Time.timeAsDouble) || pool.Livres(d.itemId) == 0) return;
            var inventario = Partida.Instancia.Inventario;
            if (!string.IsNullOrEmpty(d.municao) && !inventario.Tem(d.municao))
            { Partida.Instancia.Avisar(Textos.T("combate.sem_municao")); return; }
            var objeto = pool.TentarPegar(d.itemId);
            if (objeto == null) return;
            if (!string.IsNullOrEmpty(d.municao) && !inventario.Remover(d.municao)) { pool.Devolver(d.itemId, objeto); return; }
            estado.cadencia.TentarDisparar(Time.timeAsDouble, d.cadencia);
            float velocidade = d.velocidade * Mathf.Lerp(d.velocidadeCargaMinima, 1f, intensidade);
            // Canhão: mira de artilharia, a elevação é do jogador (a assistência em 3D puxava o tiro para baixo e
            // ele caía curto entre 15 e 32 m — revisão do Antigravity). Arco e besta: assistência + compensa a queda.
            if (d.tipo != TipoArma.Canhao) direcao = Consulta.Corrigir(origem, direcao, d, emissor, forcaAssistencia * pesoAssistencia, velocidade);
            else direcao = direcao.normalized;
            projeteis[objeto].Disparar(this, d, origem, direcao * velocidade, emissor);
            SistemaAudio.Tocar(d.audioDisparo, origem);
            mao?.Recuar(d.tipo);
            SensacaoCamera.TremerDisparo(d.tipo);
            Partida.Instancia.GastarUso(d.itemId); // o canhão é uma estação e não gasta
        }
        public bool AplicarImpacto(AlvoCombate alvo, ArmaDefinicao d, Vector3 ponto, Vector3 direcao)
        {
            if (alvo == null || !alvo.Valido || Aliancas.Aliados(Faccao.Jogador, alvo.Receptor.Faccao)) return false;
            float antes = alvo.Vida != null ? alvo.Vida.Atual : -1f;
            alvo.Receptor.ReceberDano(new Dano(d.dano, d.tipoDano, Faccao.Jogador, "jogador", ponto, direcao));
            if (alvo.Vida != null && alvo.Vida.Atual >= antes) return false;
            alvo.Piscar();
            bool forte = d.tipo == TipoArma.Canhao || alvo.PontoFraco;
            var efeito = poolImpactos.TentarPegar("impacto");
            if (efeito != null) impactos[efeito].Emitir(poolImpactos, ponto, forte, direcao);
            vibracao.Vibrar(forte);
            SistemaAudio.Tocar(d.audioAcerto, ponto);
            Acertou?.Invoke(alvo); return true;
        }
        public void Devolver(string chave, GameObject objeto) => pool.Devolver(chave, objeto);
    }
}
