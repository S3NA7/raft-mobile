using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Savana
{
    /// <summary>
    /// Recurso ou item-chave solto no chão de uma ilha temática (E5: madeira seca, fibra, fruta seca,
    /// pedras-símbolo e pá). Usa o botão Usar (<see cref="IInteragivel"/>) e salva em
    /// <see cref="DadosIlhaTematica.coletados"/> sem misturar com os colecionáveis contados no Diário.
    /// Opcionalmente exibe um brilho emissivo sutil quando o jogador chega perto (~6 m).
    /// </summary>
    public class ColetavelIlha : MonoBehaviour, IInteragivel
    {
        [Tooltip("ID estável deste objeto dentro de DadosIlhaTematica.coletados (ex.: \"savana/pedra_sol\").")]
        [SerializeField] private string idColeta = "";

        [Tooltip("ID da ilha em EstadoJogo.ilhas (ex.: \"savana\").")]
        [SerializeField] private string idIlha = "savana";

        [Tooltip("ID do ItemDefinicao entregue ao coletar.")]
        [SerializeField] private string idItem = "";

        [Min(1)]
        [SerializeField] private int quantidade = 1;

        [SerializeField] private int prioridade = 40;

        [Tooltip("Brilho emissivo sutil opcional (ligado só quando o jogador está a até distanciaBrilho).")]
        [SerializeField] private Renderer rendererBrilho;

        [Min(0.5f)]
        [SerializeField] private float distanciaBrilho = 6f;

        [SerializeField] private string eventoAudio = "coleta";

        private Transform observador;
        private float distanciaBrilhoQuad;
        private bool brilhoVisivel;
        private bool coletado;
        private string rotuloCache;
        private int versaoTextosCache = -1;

        public int Prioridade => prioridade;

        private void Awake()
        {
            distanciaBrilhoQuad = distanciaBrilho * distanciaBrilho;
            if (rendererBrilho != null)
            {
                rendererBrilho.enabled = false;
                brilhoVisivel = false;
            }
        }

        private void OnEnable()
        {
            if (!coletado) RegistroInteracao.RegistrarCone(this, transform);
        }

        private void OnDisable()
        {
            RegistroInteracao.RemoverCone(this);
        }

        private void Start()
        {
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(estado, idIlha);
            if (ilha != null && JaColetado(ilha, idColeta))
            {
                coletado = true;
                gameObject.SetActive(false);
                return;
            }

            if (rendererBrilho != null)
            {
                AtualizarObservador();
                AtualizarBrilho();
            }
        }

        private void Update()
        {
            if (coletado || rendererBrilho == null) return;
            if (observador == null)
            {
                AtualizarObservador();
                if (observador == null) return;
            }
            AtualizarBrilho();
        }

        public bool PodeInteragir(in ContextoInteracao contexto) =>
            !coletado && isActiveAndEnabled && !string.IsNullOrEmpty(idItem);

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return string.Empty;
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.F("interacao.pegar", BancoItens.Nome(idItem));
            }
            return rotuloCache;
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            Partida partida = Partida.Instancia;
            if (partida != null && !partida.PodeColetar(idItem, Mathf.Max(1, quantidade)))
            {
                partida.Avisar(Textos.T("hud.mochila_cheia"));
                return ResultadoInteracao.FaltamRecursos;
            }
            coletado = true;

            Vector3 posicao = transform.position;
            if (partida != null)
            {
                partida.Dar(idItem, Mathf.Max(1, quantidade));
                if (partida.Estado != null && !string.IsNullOrEmpty(idColeta))
                {
                    DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(partida.Estado, idIlha);
                    RegistrarColeta(ilha, idColeta);
                }
            }

            EfeitosColeta.AoColetar(idItem, posicao, false);
            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, posicao);

            RegistroInteracao.RemoverCone(this);
            gameObject.SetActive(false);
            return ResultadoInteracao.Concluida;
        }

        private void AtualizarObservador()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Jogador != null)
            {
                observador = partida.Jogador.transform;
                return;
            }
            Camera cam = Camera.main;
            if (cam != null) observador = cam.transform;
        }

        private void AtualizarBrilho()
        {
            if (rendererBrilho == null || observador == null) return;
            Vector3 diferenca = transform.position - observador.position;
            bool dentro = diferenca.sqrMagnitude <= distanciaBrilhoQuad;
            if (dentro == brilhoVisivel) return;
            brilhoVisivel = dentro;
            rendererBrilho.enabled = dentro;
        }

        private static bool JaColetado(DadosIlhaTematica ilha, string id)
        {
            if (ilha?.coletados == null || string.IsNullOrEmpty(id)) return false;
            List<string> lista = ilha.coletados;
            for (int i = 0; i < lista.Count; i++)
            {
                if (string.Equals(lista[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void RegistrarColeta(DadosIlhaTematica ilha, string id)
        {
            if (ilha == null || string.IsNullOrEmpty(id)) return;
            if (ilha.coletados == null) ilha.coletados = new List<string>();
            if (!JaColetado(ilha, id)) ilha.coletados.Add(id);
        }
    }
}
