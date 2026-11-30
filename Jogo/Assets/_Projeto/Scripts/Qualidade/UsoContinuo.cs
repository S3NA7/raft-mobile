using System;
using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.UI;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Base das medições de lixo com o jogo em uso (medir-lixo.ps1 -Telas e -Construindo): aperta os botões de verdade
    /// 4 vezes por segundo, mais rápido que uma pessoa, numa roda que se repete. Cada toque tem uma marca no Profiler.
    /// </summary>
    public abstract class UsoContinuo : MonoBehaviour
    {
        private const float Intervalo = 0.25f;

        private struct Passo
        {
            public string nome;
            public Action acao;
        }

        private readonly List<Passo> passos = new List<Passo>(48);
        private Dictionary<string, List<Button>> botoes;
        private float relogio;
        private int atual;
        private bool pronto;

        protected Partida partida;
        protected HUD hud;
        protected Jangada jangada;

        public int Toques { get; private set; }
        public int Rodadas { get; private set; }

        /// <summary>O que foi feito, para o relatório.</summary>
        public abstract string Resumo { get; }
        /// <summary>Sem isto, um botão que não faz nada passaria como "0 de lixo".</summary>
        public abstract bool UsouDeVerdade { get; }
        /// <summary>Junta os passos; devolve o que faltou (null = pronto).</summary>
        protected abstract string Montar();

        /// <summary>Prepara tudo; devolve o que faltou (null = pronto).</summary>
        public string Iniciar()
        {
            partida = Partida.Instancia;
            hud = FindAnyObjectByType<HUD>();
            jangada = FindAnyObjectByType<Jangada>();
            if (partida == null || hud == null || jangada == null) return "faltou Partida, HUD ou Jangada";
            partida.Invencivel = true;
            if (partida.Flutuacao != null) partida.Flutuacao.Ancorada = true;

            botoes = new Dictionary<string, List<Button>>();
            foreach (Button b in hud.GetComponentsInChildren<Button>(true))
            {
                if (!botoes.TryGetValue(b.name, out List<Button> lista)) botoes[b.name] = lista = new List<Button>();
                lista.Add(b);
            }
            try
            {
                string falta = Montar();
                if (falta != null) return falta;
            }
            catch (InvalidOperationException erro)
            {
                return erro.Message;
            }
            pronto = true;
            return null;
        }

        private void Update()
        {
            if (!pronto) return;
            relogio += Time.unscaledDeltaTime;
            if (relogio < Intervalo) return;
            relogio = 0f;

            Passo passo = passos[atual];
            Profiler.BeginSample(passo.nome);
            passo.acao();
            Profiler.EndSample();
            Toques++;
            atual++;
            if (atual < passos.Count) return;
            atual = 0;
            Rodadas++;
        }

        protected void Juntar(string nome, Action acao) => passos.Add(new Passo { nome = "Toque: " + nome, acao = acao });

        protected void Tocar(string nome, string nomeBotao)
        {
            Button botao = Botao(nomeBotao);
            Juntar(nome, () => botao.onClick.Invoke());
        }

        protected Button Botao(string nome)
        {
            if (!botoes.TryGetValue(nome, out List<Button> lista)) throw new InvalidOperationException("não achei o botão " + nome);
            if (lista.Count != 1) throw new InvalidOperationException($"{lista.Count} botões se chamam {nome}");
            return lista[0];
        }
    }
}
