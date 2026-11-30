using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Construcao;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    // Caracterização das entradas públicas anteriores à E1b. Não abre cena nem lê save.
    public class ComportamentoE1bTestes
    {
        private readonly List<GameObject> objetos = new List<GameObject>();
        private Partida partida;
        private Jangada jangada;
        private JogadorControle jogador;
        private static readonly BindingFlags Campos = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject Objeto(string nome)
        {
            var go = new GameObject(nome); go.SetActive(false); objetos.Add(go); return go;
        }
        private static void Campo(object alvo, string nome, object valor) => alvo.GetType().GetField(nome, Campos).SetValue(alvo, valor);
        private static void Chamar(object alvo, string nome, params object[] args) => alvo.GetType().GetMethod(nome, Campos).Invoke(alvo, args);
        [SetUp] public void Preparar()
        {
            partida = Objeto("Partida de teste").AddComponent<Partida>();
            Campo(partida, "<Estado>k__BackingField", new EstadoJogo());
            typeof(Partida).GetField("<Instancia>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, partida);
            jangada = Objeto("Jangada de teste").AddComponent<Jangada>();
            jangada.Dados.celulas.Add(new CelulaJangada(0, 0, "fundacao"));
            jangada.Dados.celulas.Add(new CelulaJangada(1, 0, "fundacao"));
            jogador = Objeto("Jogador de teste").AddComponent<JogadorControle>();
            Campo(jogador, "controlador", jogador.GetComponent<CharacterController>() ?? jogador.gameObject.AddComponent<CharacterController>());
            Campo(partida, "jangada", jangada); Campo(partida, "jogador", jogador);
        }
        [TearDown] public void Limpar()
        {
            for (int i = objetos.Count - 1; i >= 0; i--) Object.DestroyImmediate(objetos[i]);
            objetos.Clear();
            typeof(Partida).GetField("<Instancia>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
            var pool = GameObject.Find("Pool de itens"); if (pool != null) Object.DestroyImmediate(pool);
        }
        [Test] public void DanoEDesmaioPreservamMochilaERestauramStatus()
        {
            partida.Inventario.Adicionar("tabua", 3);
            partida.Estado.vida = 20; partida.Estado.fome = 1; partida.Estado.sede = 2;
            int desmaios = 0; partida.Eventos.JogadorDesmaiou += () => desmaios++;
            partida.DanoNoJogador(5, "teste"); Assert.That(partida.Estado.vida, Is.EqualTo(15));
            partida.DanoNoJogador(20, "teste"); Assert.That(partida.Estado.vida, Is.EqualTo(60));
            Assert.That(partida.Estado.fome, Is.EqualTo(40)); Assert.That(partida.Estado.sede, Is.EqualTo(40));
            Assert.That(partida.Inventario.Quantidade("tabua"), Is.EqualTo(3)); Assert.That(desmaios, Is.EqualTo(1));
        }
        [Test] public void FundacaoPerdeVidaSomeMasAUltimaPermanece()
        {
            jangada.DanificarFundacao(Vector2Int.zero, 12);
            Assert.That(jangada.Dados.Celula(0, 0).vida, Is.EqualTo(88));
            jangada.DanificarFundacao(Vector2Int.zero, 100); Assert.That(jangada.Ocupada(Vector2Int.zero), Is.False);
            jangada.DanificarFundacao(Vector2Int.right, 500); Assert.That(jangada.Dados.Celula(1, 0).vida, Is.EqualTo(1));
        }
        [Test] public void ReparoPeloUsarExigeTabuaESoCobraQuandoDanificada()
        {
            jangada.Dados.Celula(0, 0).vida = 12; jangada.Interagir(Vector2Int.zero, false);
            Assert.That(jangada.Dados.Celula(0, 0).vida, Is.EqualTo(12));
            partida.Inventario.Adicionar("tabua", Balanceamento.Atual.consertoTabuas + 1);
            jangada.Interagir(Vector2Int.zero, false); jangada.Interagir(Vector2Int.zero, false);
            Assert.That(jangada.Dados.Celula(0, 0).vida, Is.EqualTo(100));
            Assert.That(partida.Inventario.Quantidade("tabua"), Is.EqualTo(1));
        }
        [Test] public void FabricarConsomeIngredientesUmaVez()
        {
            var receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
            try
            {
                receita.resultado = "corda"; receita.quantidade = 1; receita.ingredientes = new[] { new Ingrediente("folha", 2) };
                partida.Inventario.Adicionar("folha", 2); partida.Fabricar(receita); partida.Fabricar(receita);
                Assert.That(partida.Inventario.Quantidade("corda"), Is.EqualTo(1)); Assert.That(partida.Inventario.Quantidade("folha"), Is.Zero);
            }
            finally { Object.DestroyImmediate(receita); }
        }
        [Test] public void ComerEBeberRespeitamLimiteEDevolvemCopo()
        {
            partida.Estado.fome = 98; partida.Estado.sede = 10;
            partida.Inventario.Adicionar("batata"); partida.Inventario.Adicionar("copo_agua");
            partida.UsarItem("batata"); partida.UsarItem("copo_agua"); partida.UsarItem("copo_agua");
            Assert.That(partida.Estado.fome, Is.EqualTo(100)); Assert.That(partida.Estado.sede, Is.EqualTo(50));
            Assert.That(partida.Inventario.Quantidade("copo"), Is.EqualTo(1));
        }
        [Test] public void TrocaFerramentaExigeItemEGanchoSempreDisponivel()
        {
            var ferramentas = Objeto("Ferramentas").AddComponent<FerramentasJogador>();
            ferramentas.Selecionar("vara"); Assert.That(ferramentas.Selecionada, Is.EqualTo("gancho"));
            partida.Inventario.Adicionar("vara"); ferramentas.Selecionar("vara"); Assert.That(ferramentas.Selecionada, Is.EqualTo("vara"));
            partida.Inventario.Remover("vara"); Chamar(ferramentas, "Update");
            Assert.That(ferramentas.Selecionada, Is.EqualTo("gancho"));
        }
        [Test] public void AncoraExigeBordaLivreECelulaSemEstacao()
        {
            Assert.That(jangada.PodeColocarAncora(Vector2Int.zero, 0), Is.True);
            Assert.That(jangada.PodeColocarAncora(Vector2Int.zero, 1), Is.False);
            Assert.That(jangada.PodeColocarAncora(new Vector2Int(5, 5), 0), Is.False);
            jangada.Dados.estacoes.Add(new DadosEstacao(0, 0, "grelha"));
            jangada.Mapa.Reconstruir(); // o teste mexeu direto nos dados; no jogo, a Jangada avisa o índice
            Assert.That(jangada.PodeColocarAncora(Vector2Int.zero, 0), Is.False);
        }
        [Test] public void ReceitaDaAncoraGastaMateriaisDoMar()
        {
            ReceitaDefinicao receita = null;
            foreach (var candidata in BancoItens.Receitas) if (candidata.resultado == "ancora") receita = candidata;
            Assert.That(receita, Is.Not.Null);
            foreach (var ingrediente in receita.ingredientes)
            {
                Assert.That(new[] { "tabua", "corda", "plastico" }, Does.Contain(ingrediente.id));
                partida.Inventario.Adicionar(ingrediente.id, ingrediente.quantidade);
            }
            partida.Fabricar(receita);
            Assert.That(partida.Inventario.Quantidade("ancora"), Is.EqualTo(1));
            foreach (var ingrediente in receita.ingredientes) Assert.That(partida.Inventario.Quantidade(ingrediente.id), Is.Zero);
        }
        [Test] public void FerramentaAutoralUsaAcaoDefinidaNoItem()
        {
            BancoItens.Item("gancho");
            var catalogo = (Dictionary<string, ItemDefinicao>)typeof(BancoItens).GetField("itens", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var item = ScriptableObject.CreateInstance<ItemDefinicao>();
            item.id = "ferramenta_teste"; item.equipavel = true; item.versaoDados = 2; item.acaoPrincipal = AcaoPrincipal.Vara;
            try
            {
                catalogo.Add(item.id, item); partida.Inventario.Adicionar(item.id);
                var ferramentas = Objeto("Ferramentas autorais").AddComponent<FerramentasJogador>();
                ferramentas.Selecionar(item.id);
                Assert.That(ferramentas.Selecionada, Is.EqualTo(item.id)); Assert.That(ferramentas.Acao, Is.EqualTo(AcaoPrincipal.Vara));
            }
            finally { catalogo.Remove(item.id); Object.DestroyImmediate(item); }
        }
        [Test] public void GanchoRegistraNoInicioDoPuloSemDuplicarNoFim()
        {
            var gancho = Objeto("Gancho").AddComponent<GanchoJogador>(); Campo(gancho, "mao", Objeto("Mão").transform);
            var go = Objeto("Tábua coletada"); var item = go.AddComponent<ItemFlutuante>();
            item.Configurar(BancoItens.Item("tabua"), 2); go.SetActive(true); item.Preso = true;
            ((List<ItemFlutuante>)typeof(GanchoJogador).GetField("presos", Campos).GetValue(gancho)).Add(item);
            Chamar(gancho, "Recolher", true); Assert.That(partida.Inventario.Quantidade("tabua"), Is.EqualTo(2));
            Chamar(gancho, "AtualizarPulando", 1f); Chamar(gancho, "ConcluirPulandoImediatamente");
            Assert.That(partida.Inventario.Quantidade("tabua"), Is.EqualTo(2));
        }
        [Test] public void TubaraoFogeNoTerceiroGolpeEMortoSoltaDuasCarnes()
        {
            var tubarao = Objeto("Tubarão").AddComponent<Tubarao>();
            var nado = ScriptableObject.CreateInstance<ConfiguracaoNadoTubarao>();
            try
            {
                Campo(tubarao, "nado", nado); Campo(tubarao, "jangada", jangada); Campo(tubarao, "corpo", Objeto("Corpo").transform);
                Chamar(tubarao, "PrepararVida");
                tubarao.Atingir(); tubarao.Atingir(); Assert.That(tubarao.EstadoAtual, Is.EqualTo("Recuando"));
                tubarao.Atingir(); Assert.That(tubarao.EstadoAtual, Is.EqualTo("Fugindo"));
                // A API aceita golpe direto; a mira bloqueia golpes durante a fuga.
                // No EditMode o OnEnable não roda (ItemFlutuante.Todos não muda): conta os objetos na cena.
                var antes = new System.Collections.Generic.HashSet<ItemFlutuante>(
                    Object.FindObjectsByType<ItemFlutuante>(FindObjectsInactive.Include, FindObjectsSortMode.None));
                tubarao.Atingir();
                Assert.That(tubarao.EstadoAtual, Is.EqualTo("Morto"));
                int novas = 0;
                foreach (ItemFlutuante item in Object.FindObjectsByType<ItemFlutuante>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (antes.Contains(item)) continue;
                    novas++;
                    objetos.Add(item.gameObject);
                }
                Assert.That(novas, Is.EqualTo(2), "morto solta duas carnes");
            }
            finally { Object.DestroyImmediate(nado); }
        }
    }
}
