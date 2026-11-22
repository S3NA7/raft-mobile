using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Lê os quadros que o Profiler do Unity gravou e diz QUAL função criou o lixo de memória (GC):
    /// para cada marca do Profiler (ex.: "HUD.Update() [Invoke]"), soma o lixo criado diretamente
    /// nela (sem contar as marcas de dentro). Assim dá para "conferir no Profiler" sem abrir a janela.
    /// </summary>
    public static class AnalisadorProfiler
    {
        private const string MarcaAlocacao = "GC.Alloc";

        public static void Ligar()
        {
            ProfilerDriver.ClearAllFrames();
            // Grava o editor também: assim aparece se o lixo vem do jogo ou do próprio editor.
            ProfilerDriver.profileEditor = true;
            ProfilerDriver.enabled = true;
        }

        public static void Desligar() => ProfilerDriver.enabled = false;

        /// <summary>Relatório: onde o lixo nasce, em todos os quadros e só nos quadros com pico.</summary>
        public static string Relatorio(long limitePico)
        {
            int primeiro = ProfilerDriver.firstFrameIndex;
            int ultimo = ProfilerDriver.lastFrameIndex;
            if (primeiro < 0 || ultimo < primeiro) return "O Profiler não gravou nenhum quadro (não deu para atribuir o lixo).\n";

            var emTodos = new Dictionary<string, double>();
            var emPicos = new Dictionary<string, double>();
            int quadros = 0;
            int quadrosPico = 0;
            var filhos = new List<int>();

            for (int quadro = primeiro; quadro <= ultimo; quadro++)
            {
                // Todas as threads do quadro (a principal é a 0; o lixo pode nascer em outra).
                var doQuadro = new Dictionary<string, double>();
                double total = 0;
                bool algumaValida = false;
                for (int thread = 0; thread < 64; thread++)
                {
                    using (HierarchyFrameDataView vista = ProfilerDriver.GetHierarchyFrameDataView(quadro, thread,
                               HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnGcMemory, false))
                    {
                        if (vista == null || !vista.valid)
                        {
                            if (thread > 0) break;
                            continue;
                        }
                        algumaValida = true;
                        string prefixo = thread == 0 ? "" : $"[{vista.threadName}] ";
                        total += SomarProprio(vista, vista.GetRootItemID(), doQuadro, filhos, "", prefixo);
                    }
                }
                if (!algumaValida) continue;
                quadros++;
                bool pico = total >= limitePico;
                if (pico) quadrosPico++;
                foreach (KeyValuePair<string, double> par in doQuadro)
                {
                    Acumular(emTodos, par.Key, par.Value);
                    if (pico) Acumular(emPicos, par.Key, par.Value);
                }
            }

            // O que nasce em código do jogo (Jogo.dll) é o que importa no celular; o resto é do editor
            // (ex.: FlushDirty, que atualiza a hierarquia quando objetos mudam) e não existe no APK.
            double doJogo = emTodos.Where(p => p.Key.Contains("Jogo.dll!")).Sum(p => p.Value) / System.Math.Max(1, quadros);
            double doEditor = emTodos.Where(p => !p.Key.Contains("Jogo.dll!")).Sum(p => p.Value) / System.Math.Max(1, quadros);

            var texto = new StringBuilder();
            texto.AppendLine($"Profiler: {quadros} quadros lidos, {quadrosPico} com pico.");
            texto.AppendLine($"LIXO DO CÓDIGO DO JOGO: {doJogo:0.0} B/quadro em média (meta: 0). " +
                             $"Do editor/Unity (não existe no celular): {doEditor:0} B/quadro.");
            texto.AppendLine("Onde o lixo nasce (todos os quadros, média por quadro):");
            Escrever(texto, emTodos, quadros);
            if (quadrosPico > 0)
            {
                texto.AppendLine("Onde o lixo nasce nos quadros com pico (média por quadro com pico):");
                Escrever(texto, emPicos, quadrosPico);
            }
            return texto.ToString();
        }

        /// <summary>
        /// Percorre a árvore do quadro. O lixo "próprio" de uma marca é o total dela menos o das marcas
        /// filhas (as marcas GC.Alloc contam como da mãe). Devolve o total do item.
        /// </summary>
        private static double SomarProprio(HierarchyFrameDataView vista, int item, Dictionary<string, double> doQuadro, List<int> filhos, string caminho, string prefixo)
        {
            double total = vista.GetItemColumnDataAsFloat(item, HierarchyFrameDataView.columnGcMemory);
            filhos.Clear();
            vista.GetItemChildren(item, filhos);
            int[] meus = filhos.ToArray();
            double dosFilhos = 0;
            double totalFilhos = 0;
            string nome = vista.GetItemName(item);
            string meuCaminho = string.IsNullOrEmpty(caminho) ? nome : caminho + " > " + nome;
            foreach (int filho in meus)
            {
                string nomeFilho = vista.GetItemName(filho);
                double gcFilho = vista.GetItemColumnDataAsFloat(filho, HierarchyFrameDataView.columnGcMemory);
                totalFilhos += gcFilho;
                if (nomeFilho == MarcaAlocacao || gcFilho <= 0) continue;
                dosFilhos += SomarProprio(vista, filho, doQuadro, filhos, meuCaminho, prefixo);
            }
            // A raiz pode vir sem valor: o total do quadro é a soma dos filhos.
            if (total <= 0 && totalFilhos > 0) total = totalFilhos;
            double proprio = total - dosFilhos;
            if (proprio > 0 && !string.IsNullOrEmpty(caminho)) Acumular(doQuadro, prefixo + Encurtar(meuCaminho), proprio);
            return total;
        }

        /// <summary>Só as três últimas marcas do caminho (o resto é sempre PlayerLoop > Update...).</summary>
        private static string Encurtar(string caminho)
        {
            string[] partes = caminho.Split(new[] { " > " }, System.StringSplitOptions.None);
            return string.Join(" > ", partes.Skip(System.Math.Max(0, partes.Length - 3)));
        }

        private static void Acumular(Dictionary<string, double> mapa, string chave, double valor)
        {
            mapa.TryGetValue(chave, out double atual);
            mapa[chave] = atual + valor;
        }

        private static void Escrever(StringBuilder texto, Dictionary<string, double> mapa, int quadros)
        {
            foreach (KeyValuePair<string, double> par in mapa.OrderByDescending(p => p.Value).Take(10))
            {
                double media = par.Value / System.Math.Max(1, quadros);
                if (media < 1) continue;
                texto.AppendLine($"  {media,9:0} B  {par.Key}");
            }
        }
    }
}
