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
    /// Baú submerso no fundo da baía rasa da Ilha Pirata (E10): ao usar, abre a tampa (-75° em X local),
    /// entrega o saque guardado (<c>sucata_rara</c>, <c>polvora</c>, <c>cartucho</c>) e salva em
    /// <c>DadosIlhaTematica.coletados</c>. Desliga o <c>Update</c> fora da animação.
    /// </summary>
    public class BauSubmersoInteragivel : MonoBehaviour, IInteragivel
    {
        [SerializeField] private string idIlha = "pirata";
        [SerializeField] private string idColeta = "pirata/bau_submerso";
        [SerializeField] private int prioridade = 35;
        [SerializeField] private Transform tampa;
        [SerializeField] private Vector3 rotacaoAbertaExtra = new Vector3(-75f, 0f, 0f);
        [Min(0.05f)]
        [SerializeField] private float duracao = 0.65f;
        [SerializeField] private GameObject visualBrilho;
        [SerializeField] private PilhaItem[] itens = new PilhaItem[0];
        [SerializeField] private string chaveRotulo = "pirata.abrir_bau_submerso";
        [SerializeField] private string eventoAudio = "bau_abre";

        private Quaternion rotacaoFechada;
        private Quaternion rotacaoAberta;
        private bool inicializado;
        private bool aberto;
        private float tempo;
        private string rotuloCache;
        private int versaoTextosCache = -1;

        public int Prioridade => prioridade;

        private void Awake()
        {
            GarantirInicializado();
            enabled = false;
        }

        private void OnEnable()
        {
            if (!aberto) RegistroInteracao.RegistrarCone(this, transform);
        }

        private void OnDisable()
        {
            RegistroInteracao.RemoverCone(this);
        }

        private void Start()
        {
            GarantirInicializado();
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(estado, idIlha);
            if (ilha != null && JaColetado(ilha, idColeta))
            {
                aberto = true;
                if (tampa != null) tampa.localRotation = rotacaoAberta;
                if (visualBrilho != null) visualBrilho.SetActive(false);
                RegistroInteracao.RemoverCone(this);
                enabled = false;
            }
        }

        public bool PodeInteragir(in ContextoInteracao contexto) => !aberto && isActiveAndEnabled;

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return string.Empty;
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.T(chaveRotulo);
            }
            return rotuloCache;
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            GarantirInicializado();
            aberto = true;
            RegistroInteracao.RemoverCone(this);

            Partida partida = Partida.Instancia;
            if (partida != null)
            {
                if (itens != null)
                {
                    for (int i = 0; i < itens.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(itens[i].id) && itens[i].quantidade > 0)
                            partida.Dar(itens[i].id, itens[i].quantidade);
                    }
                }
                if (partida.Estado != null && !string.IsNullOrEmpty(idColeta))
                {
                    DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(partida.Estado, idIlha);
                    Registrar(ilha, idColeta);
                }
            }

            if (visualBrilho != null) visualBrilho.SetActive(false);
            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);

            if (tampa != null)
            {
                tempo = 0f;
                enabled = true;
            }
            return ResultadoInteracao.Concluida;
        }

        private void Update()
        {
            if (tampa == null)
            {
                enabled = false;
                return;
            }

            tempo += Time.deltaTime;
            float u = Mathf.Clamp01(tempo / Mathf.Max(0.05f, duracao));
            float suave = u * u * (3f - 2f * u);
            tampa.localRotation = Quaternion.SlerpUnclamped(rotacaoFechada, rotacaoAberta, suave);
            if (u >= 1f) enabled = false;
        }

        private void GarantirInicializado()
        {
            if (inicializado) return;
            inicializado = true;
            if (tampa != null)
            {
                rotacaoFechada = tampa.localRotation;
                rotacaoAberta = rotacaoFechada * Quaternion.Euler(rotacaoAbertaExtra);
            }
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

        private static void Registrar(DadosIlhaTematica ilha, string id)
        {
            if (ilha == null || string.IsNullOrEmpty(id)) return;
            if (ilha.coletados == null) ilha.coletados = new List<string>();
            if (!JaColetado(ilha, id)) ilha.coletados.Add(id);
        }
    }
}
