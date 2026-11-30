using System;
using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.UI;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// FIX-04 (medir-lixo.ps1 -Telas): usa a Mochila, o Fabricar e o baú sem parar enquanto o lixo é medido, apertando
    /// os botões de verdade 4 vezes por segundo (mais rápido que uma pessoa). Cada toque tem uma marca no Profiler.
    /// A roda inteira: abrir, escolher um item, ordenar, trocar de aba, as 4 categorias (escolher a receita e fabricar
    /// duas vezes em cada), fechar, abrir o baú, guardar, pegar e ordenar.
    /// </summary>
    public class UsoContinuoTelas : MonoBehaviour
    {
        private const float Intervalo = 0.25f;

        public int Toques { get; private set; }
        public int Rodadas { get; private set; }
        public int Fabricacoes { get; private set; }
        public int Transferencias { get; private set; }

        private struct Passo
        {
            public string nome;
            public Action acao;
        }

        private readonly List<Passo> passos = new List<Passo>(40);
        private readonly Button[] mochilaNoBau = new Button[Inventario.EspacosBarra + Inventario.EspacosMochila];
        private readonly Button[] espacosBau = new Button[BausDaJangada.EspacosPequeno];
        private readonly Button[] espacosMochila = new Button[Inventario.EspacosBarra + Inventario.EspacosMochila];
        private Dictionary<string, List<Button>> botoes;
        private Partida partida;
        private HUD hud;
        private DadosEstacao bau;
        private float relogio;
        private int atual;
        private bool pronto;

        /// <summary>Prepara tudo; devolve o que faltou (null = pronto).</summary>
        public string Iniciar()
        {
            partida = Partida.Instancia;
            hud = FindAnyObjectByType<HUD>();
            Jangada jangada = FindAnyObjectByType<Jangada>();
            if (partida == null || hud == null || jangada == null) return "faltou Partida, HUD ou Jangada";
            partida.Invencivel = true;
            if (partida.Flutuacao != null) partida.Flutuacao.Ancorada = true;
            bau = BauDeProva.Criar(partida, jangada);
            if (bau == null) return "não achei célula livre para o baú";

            botoes = new Dictionary<string, List<Button>>();
            foreach (Button b in hud.GetComponentsInChildren<Button>(true))
            {
                if (!botoes.TryGetValue(b.name, out List<Button> lista)) botoes[b.name] = lista = new List<Button>();
                lista.Add(b);
            }

            try
            {
                for (int i = Inventario.EspacosBarra; i < espacosMochila.Length; i++)
                {
                    espacosMochila[i] = Botao("Espaco " + i);
                    mochilaNoBau[i] = Botao("Mochila espaco " + i);
                }
                for (int i = 0; i < espacosBau.Length; i++) espacosBau[i] = Botao("Bau espaco " + i);

                Juntar("Abrir a mochila", hud.AlternarMochila);
                Juntar("Escolher um item", () => TocarOcupado(partida.Inventario.Espacos, espacosMochila));
                Tocar("Ordenar", "Ordenar");
                Tocar("Aba Fabricar", "Aba fabricar");
                string[] filtros = { "Filtro ferramentas", "Filtro sobrevivencia", "Filtro jangada", "Filtro materiais" };
                for (int c = 0; c < filtros.Length; c++)
                {
                    ReceitaDefinicao receita = ReceitaLivre((CategoriaFabricacao)c);
                    if (receita == null) return "nenhuma receita livre em " + filtros[c];
                    Juntar("Preparar ingredientes", () => Repor(receita)); // fora do toque: o jogo não faz isto
                    Tocar(filtros[c], filtros[c]);
                    Tocar("Escolher a receita", "Receita " + receita.resultado);
                    Button fabricar = Botao("Fabricar");
                    for (int vez = 0; vez < 2; vez++)
                    {
                        Juntar("Fabricar", () =>
                        {
                            int antes = partida.Inventario.Quantidade(receita.resultado);
                            fabricar.onClick.Invoke();
                            if (partida.Inventario.Quantidade(receita.resultado) > antes) Fabricacoes++;
                        });
                    }
                }
                Tocar("Aba Mochila", "Aba mochila");
                Juntar("Fechar a mochila", hud.AlternarMochila);
                Juntar("Abrir o baú", () => partida.AbrirBau(bau));
                Juntar("Guardar no baú", () => Transferir(partida.Inventario.Espacos, mochilaNoBau));
                Tocar("Guardar iguais", "Guardar iguais");
                Juntar("Pegar do baú", () => Transferir(partida.Baus.De(bau), espacosBau));
                Tocar("Pegar tudo", "Pegar tudo");
                Tocar("Ordenar baú", "Ordenar bau");
                Juntar("Devolver ao baú", () => Transferir(partida.Inventario.Espacos, mochilaNoBau));
                Juntar("Fechar o baú", partida.FecharBau);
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

        private void Juntar(string nome, Action acao) => passos.Add(new Passo { nome = "Toque: " + nome, acao = acao });

        private void Tocar(string nome, string nomeBotao)
        {
            Button botao = Botao(nomeBotao);
            Juntar(nome, () => botao.onClick.Invoke());
        }

        private Button Botao(string nome)
        {
            if (!botoes.TryGetValue(nome, out List<Button> lista)) throw new InvalidOperationException("não achei o botão " + nome);
            if (lista.Count != 1) throw new InvalidOperationException($"{lista.Count} botões se chamam {nome}");
            return lista[0];
        }

        /// <summary>Uma receita que não precisa de projeto e cujos ingredientes e resultado cabem na mochila.</summary>
        private static ReceitaDefinicao ReceitaLivre(CategoriaFabricacao categoria)
        {
            foreach (ReceitaDefinicao receita in BancoItens.Receitas)
            {
                if (receita == null || receita.precisaBlueprint) continue;
                ItemDefinicao item = BancoItens.Item(receita.resultado);
                CategoriaItem tipo = item != null ? item.categoria : CategoriaItem.Material;
                if (LogicaFabricacao.CategoriaDe(receita.resultado, tipo) == categoria) return receita;
            }
            return null;
        }

        /// <summary>Tira o que foi fabricado na volta anterior e devolve os ingredientes de duas fabricações.</summary>
        private void Repor(ReceitaDefinicao receita)
        {
            Inventario inventario = partida.Inventario;
            int sobrou = inventario.Quantidade(receita.resultado);
            if (sobrou > 0) inventario.Remover(receita.resultado, sobrou);
            Ingrediente[] ingredientes = receita.ingredientes;
            for (int i = 0; i < ingredientes.Length; i++)
            {
                int falta = ingredientes[i].quantidade * 2 - inventario.Quantidade(ingredientes[i].id);
                if (falta > 0) inventario.TentarAdicionar(ingredientes[i].id, falta);
            }
        }

        private static int PrimeiroOcupado(RecipienteItens recipiente, Button[] alvo)
        {
            for (int i = 0; i < alvo.Length && i < recipiente.Capacidade; i++)
                if (alvo[i] != null && !recipiente.Espaco(i).Vazio) return i;
            return -1;
        }

        private static void TocarOcupado(RecipienteItens recipiente, Button[] alvo)
        {
            int i = PrimeiroOcupado(recipiente, alvo);
            if (i >= 0) alvo[i].onClick.Invoke();
        }

        private void Transferir(RecipienteItens origem, Button[] alvo)
        {
            int i = PrimeiroOcupado(origem, alvo);
            if (i < 0) return;
            int antes = origem.Espaco(i).quantidade;
            alvo[i].onClick.Invoke();
            if (origem.Espaco(i).Vazio || origem.Espaco(i).quantidade < antes) Transferencias++;
        }
    }
}
