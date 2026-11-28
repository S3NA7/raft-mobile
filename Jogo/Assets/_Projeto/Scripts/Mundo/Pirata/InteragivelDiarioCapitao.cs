using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Pirata
{
    /// <summary>
    /// Interação no Diário do Capitão dentro da cabine do navio naufragado (E10):
    /// mostra em texto curto a combinação das 3 alavancas do cofre e, na primeira leitura,
    /// entrega o item <c>diario_capitao</c> na mochila (salvo em <c>DadosIlhaTematica.coletados</c>).
    /// Pode ser relido quantas vezes o jogador quiser. Zero lixo por quadro.
    /// </summary>
    public class InteragivelDiarioCapitao : MonoBehaviour, IInteragivel
    {
        [SerializeField] private int prioridade = 22;
        [SerializeField] private string idIlha = "pirata";
        [SerializeField] private string idColetaItem = "pirata/diario_capitao";
        [SerializeField] private string idItemEntregue = "diario_capitao";
        [SerializeField] private string chaveRotulo = "pirata.ler_diario";
        [SerializeField] private string chaveMensagem = "pirata.diario_combinacao";
        [SerializeField] private Renderer rendererBrilho;
        [Min(0.5f)]
        [SerializeField] private float distanciaBrilho = 6f;
        [SerializeField] private string eventoAudio = "colecionavel";

        private Transform observador;
        private float distanciaBrilhoQuad;
        private bool brilhoVisivel;
        private bool itemJaEntregue;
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

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable() => RegistroInteracao.RemoverCone(this);

        private void Start()
        {
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(estado, idIlha);
            itemJaEntregue = ilha != null && JaRegistrado(ilha, idColetaItem);

            if (rendererBrilho != null)
            {
                AtualizarObservador();
                AtualizarBrilho();
            }
        }

        private void Update()
        {
            if (rendererBrilho == null) return;
            if (observador == null)
            {
                AtualizarObservador();
                if (observador == null) return;
            }
            AtualizarBrilho();
        }

        public bool PodeInteragir(in ContextoInteracao contexto) => isActiveAndEnabled;

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = string.IsNullOrEmpty(chaveRotulo) || string.Equals(chaveRotulo, "pirata.ler_diario", StringComparison.Ordinal)
                    ? Textos.T("pirata.ler_diario_curto")
                    : Textos.T(chaveRotulo);
            }
            return rotuloCache;
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            Partida partida = Partida.Instancia;
            if (partida != null)
            {
                if (!itemJaEntregue && !string.IsNullOrEmpty(idItemEntregue))
                {
                    itemJaEntregue = true;
                    partida.Dar(idItemEntregue, 1);
                    if (partida.Estado != null && !string.IsNullOrEmpty(idColetaItem))
                    {
                        DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(partida.Estado, idIlha);
                        Registrar(ilha, idColetaItem);
                    }
                    if (!string.IsNullOrEmpty(eventoAudio))
                        SistemaAudio.Tocar(eventoAudio, transform.position);
                }

                partida.Avisar(Textos.T(chaveMensagem));
            }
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
            bool dentro = (transform.position - observador.position).sqrMagnitude <= distanciaBrilhoQuad;
            if (dentro == brilhoVisivel) return;
            brilhoVisivel = dentro;
            rendererBrilho.enabled = dentro;
        }

        private static bool JaRegistrado(DadosIlhaTematica ilha, string id)
        {
            if (ilha?.coletados == null || string.IsNullOrEmpty(id)) return false;
            List<string> lista = ilha.coletados;
            for (int i = 0; i < lista.Count; i++)
            {
                if (string.Equals(lista[i], id, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void Registrar(DadosIlhaTematica ilha, string id)
        {
            if (ilha == null || string.IsNullOrEmpty(id)) return;
            if (ilha.coletados == null) ilha.coletados = new List<string>();
            if (!JaRegistrado(ilha, id)) ilha.coletados.Add(id);
        }
    }
}
