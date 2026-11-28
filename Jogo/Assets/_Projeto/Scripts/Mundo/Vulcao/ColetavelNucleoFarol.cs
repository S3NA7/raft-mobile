using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Progressao;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Recompensa final dentro da câmara atrás da PortaSelos na Ilha Vulcão (E12, GDD seção 14):
    /// ao interagir pelo botão Usar, entrega o item <c>nucleo_farol</c>, ensina a receita do
    /// Farol de Resgate (<see cref="Partida.AprenderReceita"/> com <c>"farol"</c>), concede XP
    /// e salva a coleta em <see cref="DadosIlhaTematica.coletados"/>.
    /// Zero alocação no Update.
    /// </summary>
    public class ColetavelNucleoFarol : MonoBehaviour, IInteragivel
    {
        [SerializeField] private string idIlha = "vulcao";
        [SerializeField] private string idColeta = "vulcao/nucleo_farol";
        [SerializeField] private string idItemNucleo = "nucleo_farol";
        [SerializeField] private string idReceitaFarol = "farol";
        [Min(0)] [SerializeField] private int xpAoColetar = 150;
        [SerializeField] private int prioridade = 50;

        [Tooltip("Transform do modelo NucleoFarol que gira e flutua suavemente sobre o altar.")]
        [SerializeField] private Transform visualGiratorio;

        [SerializeField] private float velocidadeGiro = 38f;
        [SerializeField] private float amplitudeFlutuacao = 0.06f;
        [SerializeField] private float frequenciaFlutuacao = 1.9f;
        [SerializeField] private string eventoAudio = "puzzle_resolvido";

        private Vector3 posBaseVisual;
        private bool coletado;
        private string rotuloCache;
        private int versaoTextosCache = -1;

        public int Prioridade => prioridade;

        private void Awake()
        {
            if (visualGiratorio != null)
                posBaseVisual = visualGiratorio.localPosition;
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
            }
        }

        private void Update()
        {
            if (coletado || visualGiratorio == null) return;
            visualGiratorio.Rotate(0f, velocidadeGiro * Time.deltaTime, 0f, Space.Self);
            float dy = Mathf.Sin(Time.time * frequenciaFlutuacao) * amplitudeFlutuacao;
            visualGiratorio.localPosition = new Vector3(posBaseVisual.x, posBaseVisual.y + dy, posBaseVisual.z);
        }

        public bool PodeInteragir(in ContextoInteracao contexto) => !coletado && isActiveAndEnabled;

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return string.Empty;
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.T("vulcao.pegar_nucleo");
            }
            return rotuloCache;
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            coletado = true;

            Vector3 posicao = transform.position;
            Partida partida = Partida.Instancia;
            if (partida != null)
            {
                if (!string.IsNullOrEmpty(idItemNucleo))
                    partida.Dar(idItemNucleo, 1);

                if (!string.IsNullOrEmpty(idReceitaFarol))
                {
                    partida.AprenderReceita(idReceitaFarol);
                    if (partida.Estado != null)
                        PersistirPuzzle.AprenderReceita(partida.Estado, idReceitaFarol);
                }

                if (partida.Estado != null && !string.IsNullOrEmpty(idColeta))
                {
                    DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(partida.Estado, idIlha);
                    RegistrarColeta(ilha, idColeta);
                }

                partida.Avisar(Textos.T("vulcao.nucleo_coletado"));
            }

            if (xpAoColetar > 0)
                SistemaProgressao.Instancia?.GanharXP(FontesXP.Puzzle, xpAoColetar, idColeta);

            EfeitosColeta.AoColetar(idItemNucleo, posicao, false);
            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, posicao);

            RegistroInteracao.RemoverCone(this);
            gameObject.SetActive(false);
            return ResultadoInteracao.Concluida;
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
