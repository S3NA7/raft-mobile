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
        /// <summary>O que roda dentro do PlayerLoop existe no celular, mesmo sem "Jogo.dll" no caminho (Canvas, textos...).</summary>
        private const string MarcaJogo = "(no jogo) ";

        public static void Ligar()
        {
            ProfilerDriver.ClearAllFrames();
            // Grava o editor também: assim aparece se o lixo vem do jogo ou do próprio editor.
            ProfilerDriver.profileEditor = true;
            // As pilhas deixam a medição mais lenta, mas não mudam os bytes contados.
            ProfilerDriver.memoryRecordMode = ComPilhas ? ProfilerMemoryRecordMode.GCAlloc : ProfilerMemoryRecordMode.None;
            ProfilerDriver.enabled = true;
        }

        /// <summary>Esquece os quadros já gravados: daqui em diante só conta o trecho medido.</summary>
        public static void Limpar() => ProfilerDriver.ClearAllFrames();

        public static void Desligar()
        {
            ProfilerDriver.enabled = false;
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.None;
        }

        /// <summary>medir-lixo.ps1 -Pilhas: junta ao relatório a função que criou cada lixo dentro do jogo.</summary>
        public static bool ComPilhas => System.Environment.GetEnvironmentVariable("JOGO_LIXO_PILHAS") == "1";

        /// <summary>
        /// Quem criou cada lixo na thread principal, dentro do PlayerLoop (total no trecho, vezes e pilha). Lê os dados
        /// brutos: pela árvore (HierarchyFrameDataView), a mesma pilha voltava para todas as alocações.
        /// </summary>
        public static string RelatorioPilhas()
        {
            var bytes = new Dictionary<string, double>();
            var vezes = new Dictionary<string, int>();
            var enderecos = new List<ulong>();
            var nomes = new List<string>(); // as marcas que contêm a amostra atual, da raiz para dentro
            var fins = new List<int>();     // até qual amostra cada uma vai
            for (int quadro = ProfilerDriver.firstFrameIndex; quadro >= 0 && quadro <= ProfilerDriver.lastFrameIndex; quadro++)
            {
                using (RawFrameDataView vista = ProfilerDriver.GetRawFrameDataView(quadro, 0))
                {
                    if (vista == null || !vista.valid) continue;
                    int marcaAlocacao = vista.GetMarkerId(MarcaAlocacao);
                    if (marcaAlocacao == FrameDataView.invalidMarkerId) continue;
                    nomes.Clear();
                    fins.Clear();
                    for (int i = 0; i < vista.sampleCount; i++)
                    {
                        while (fins.Count > 0 && i > fins[fins.Count - 1])
                        {
                            fins.RemoveAt(fins.Count - 1);
                            nomes.RemoveAt(nomes.Count - 1);
                        }
                        if (vista.GetSampleMarkerId(i) != marcaAlocacao)
                        {
                            nomes.Add(vista.GetSampleName(i));
                            fins.Add(i + vista.GetSampleChildrenCountRecursive(i));
                            continue;
                        }
                        if (!nomes.Exists(n => n.Contains("PlayerLoop"))) continue;
                        enderecos.Clear();
                        vista.GetSampleCallstack(i, enderecos);
                        string chave = nomes[nomes.Count - 1] + "\n" + Pilha(vista, enderecos);
                        Acumular(bytes, chave, vista.GetSampleMetadataAsLong(i, 0));
                        vezes.TryGetValue(chave, out int atual);
                        vezes[chave] = atual + 1;
                    }
                }
            }

            int quadros = System.Math.Max(1, ProfilerDriver.lastFrameIndex - ProfilerDriver.firstFrameIndex + 1);
            // O SetText do TextMesh Pro só guarda uma cópia do texto no editor (#if UNITY_EDITOR em TMP_Text.cs).
            double soNoEditor = bytes.Where(p => p.Key.Contains("InternalTextBackingArrayToString")).Sum(p => p.Value) / quadros;
            double total = bytes.Values.Sum() / quadros;
            var texto = new StringBuilder();
            texto.AppendLine($"PELAS PILHAS: {total:0.00} B/quadro; {soNoEditor:0.00} são cópias de texto que o TextMesh Pro só faz no " +
                             $"editor; sobram {total - soNoEditor:0.00} B/quadro que existem no celular.");
            texto.AppendLine("Funções que criaram lixo dentro do jogo (total no trecho medido):");
            foreach (KeyValuePair<string, double> par in bytes.OrderByDescending(p => p.Value).Take(30))
            {
                texto.AppendLine($"  {par.Value,7:0} B em {vezes[par.Key],4} vez(es)  {par.Key}");
            }
            return texto.ToString();
        }

        /// <summary>As primeiras 6 chamadas com nome, sem as internas do Unity e do Mono.</summary>
        private static string Pilha(FrameDataView vista, List<ulong> enderecos)
        {
            var linhas = new List<string>();
            foreach (ulong endereco in enderecos)
            {
                FrameDataView.MethodInfo metodo = vista.ResolveMethodInfo(endereco);
                string nome = metodo.methodName;
                if (string.IsNullOrEmpty(nome) || nome.Contains("(wrapper ") || nome.StartsWith("mono_") ||
                    nome.Contains("ves_icall") || nome.Contains("StackWalker") || nome.Contains("PlatformStacktrace") ||
                    nome.Contains("profiling::")) continue;
                string arquivo = string.IsNullOrEmpty(metodo.sourceFileName) ? ""
                    : $" ({System.IO.Path.GetFileName(metodo.sourceFileName)}:{metodo.sourceFileLine})";
                linhas.Add("            " + nome + arquivo);
                if (linhas.Count == 6) break;
            }
            return linhas.Count == 0 ? "            (sem pilha)" : string.Join("\n", linhas);
        }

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
            double noCelular = emTodos.Where(p => p.Key.Contains(MarcaJogo)).Sum(p => p.Value) / System.Math.Max(1, quadros);

            var texto = new StringBuilder();
            texto.AppendLine($"Profiler: {quadros} quadros lidos, {quadrosPico} com pico.");
            texto.AppendLine($"LIXO DO CÓDIGO DO JOGO: {doJogo:0.0} B/quadro em média (meta: 0). " +
                             $"Fora do código do jogo (Unity e editor): {doEditor:0} B/quadro.");
            texto.AppendLine($"LIXO DENTRO DO JOGO, COM A UNITY E OS TEXTOS (PlayerLoop, o que pode existir no celular): {noCelular:0.0} B/quadro.");
            texto.AppendLine("Tudo o que forma esse total (B por quadro, em média):");
            foreach (KeyValuePair<string, double> par in emTodos.Where(p => p.Key.Contains(MarcaJogo)).OrderByDescending(p => p.Value))
                texto.AppendLine($"  {par.Value / System.Math.Max(1, quadros),9:0.00} B  {par.Key.Replace(MarcaJogo, "")}");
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
            if (proprio > 0 && !string.IsNullOrEmpty(caminho)) Acumular(doQuadro, prefixo + (meuCaminho.Contains("PlayerLoop") ? MarcaJogo : "") + Encurtar(meuCaminho), proprio);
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
