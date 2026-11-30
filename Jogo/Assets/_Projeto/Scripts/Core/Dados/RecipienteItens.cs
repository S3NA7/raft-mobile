using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Como um item se comporta na mochila e nos baús (dados puros, sem ScriptableObject).</summary>
    public readonly struct RegraItem
    {
        /// <summary>Quantos cabem num espaço.</summary>
        public readonly int pilhaMaxima;
        /// <summary>Item-chave (projeto, peça de puzzle...): vai para a bolsa à parte, que não tem limite.</summary>
        public readonly bool chave;
        /// <summary>Usos até quebrar; 0 = não gasta.</summary>
        public readonly int usos;
        /// <summary>Procura lugar primeiro na barra (ferramentas e armas).</summary>
        public readonly bool barra;
        /// <summary>Não sai da mochila (o gancho, que o jogador sempre tem).</summary>
        public readonly bool fixo;

        public RegraItem(int pilhaMaxima, bool chave = false, int usos = 0, bool barra = false, bool fixo = false)
        {
            this.pilhaMaxima = Math.Max(1, pilhaMaxima);
            this.chave = chave;
            this.usos = Math.Max(0, usos);
            this.barra = barra;
            this.fixo = fixo;
        }
    }

    /// <summary>
    /// Espaços com pilhas limitadas (V1-03): a mochila, a barra e os baús. Trabalha direto na lista do save, então
    /// não existe cópia para dessincronizar. Lógica pura e sem lixo: avisa só os espaços que mudaram.
    /// </summary>
    public sealed class RecipienteItens
    {
        private readonly List<EspacoItem> espacos;
        private readonly Func<string, RegraItem> regras;

        /// <summary>Avisa o índice do espaço que mudou (a tela redesenha só ele).</summary>
        public event Action<int> EspacoMudou;

        public RecipienteItens(List<EspacoItem> espacos, int capacidade, Func<string, RegraItem> regras)
        {
            this.espacos = espacos ?? throw new ArgumentNullException(nameof(espacos));
            this.regras = regras ?? throw new ArgumentNullException(nameof(regras));
            Ampliar(capacidade);
            // Save editado ou de versão de teste: nada de quantidade negativa nem durabilidade fora de 0 a 1.
            for (int i = 0; i < espacos.Count; i++) espacos[i] = Normalizar(espacos[i]);
        }

        public int Capacidade => espacos.Count;
        public EspacoItem Espaco(int indice) => espacos[indice];
        public RegraItem Regra(string id) => regras(id);

        /// <summary>Aumenta o número de espaços. Nunca diminui, para não sumir com itens.</summary>
        public void Ampliar(int capacidade)
        {
            while (espacos.Count < capacidade)
            {
                espacos.Add(default);
                EspacoMudou?.Invoke(espacos.Count - 1);
            }
        }

        public int Quantidade(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            int total = 0;
            for (int i = 0; i < espacos.Count; i++)
                if (!espacos[i].Vazio && espacos[i].id == id) total += espacos[i].quantidade;
            return total;
        }

        public int EspacosLivres
        {
            get
            {
                int livres = 0;
                for (int i = 0; i < espacos.Count; i++) if (espacos[i].Vazio) livres++;
                return livres;
            }
        }

        /// <summary>Quantas unidades deste item (novas) ainda cabem.</summary>
        public int CabeQuantos(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            int maximo = regras(id).pilhaMaxima;
            long cabe = 0;
            for (int i = 0; i < espacos.Count; i++)
            {
                EspacoItem e = espacos[i];
                if (e.Vazio) cabe += maximo;
                else if (Empilha(e, id, 1f)) cabe += Math.Max(0, maximo - e.quantidade);
            }
            return (int)Math.Min(int.MaxValue, cabe);
        }

        /// <summary>
        /// Guarda o que couber: primeiro completa as pilhas do mesmo item, depois usa espaços vazios, a partir de
        /// <paramref name="preferirDe"/> (os espaços antes dele só entram se faltar lugar). Devolve o que NÃO coube.
        /// </summary>
        public int Adicionar(string id, int quantidade, float durabilidade = 1f, int preferirDe = 0)
        {
            if (string.IsNullOrEmpty(id) || quantidade <= 0) return 0;
            int maximo = regras(id).pilhaMaxima;
            durabilidade = Limitar(durabilidade);
            for (int i = 0; i < espacos.Count && quantidade > 0; i++)
            {
                EspacoItem e = espacos[i];
                if (e.Vazio || !Empilha(e, id, durabilidade) || e.quantidade >= maximo) continue;
                int cabe = Math.Min(quantidade, maximo - e.quantidade);
                e.quantidade += cabe;
                quantidade -= cabe;
                Definir(i, e);
            }
            int inicio = Math.Max(0, Math.Min(preferirDe, espacos.Count));
            for (int passo = 0; passo < 2 && quantidade > 0; passo++)
            {
                int de = passo == 0 ? inicio : 0, ate = passo == 0 ? espacos.Count : inicio;
                for (int i = de; i < ate && quantidade > 0; i++)
                {
                    if (!espacos[i].Vazio) continue;
                    int cabe = Math.Min(quantidade, maximo);
                    quantidade -= cabe;
                    Definir(i, new EspacoItem(id, cabe, durabilidade));
                }
            }
            return quantidade;
        }

        /// <summary>Tira a quantidade pedida, dos últimos espaços para os primeiros. Tudo ou nada.</summary>
        public bool Remover(string id, int quantidade)
        {
            if (quantidade <= 0 || Quantidade(id) < quantidade) return false;
            for (int i = espacos.Count - 1; i >= 0 && quantidade > 0; i--)
            {
                EspacoItem e = espacos[i];
                if (e.Vazio || e.id != id) continue;
                int tira = Math.Min(quantidade, e.quantidade);
                quantidade -= tira;
                e.quantidade -= tira;
                Definir(i, e.quantidade > 0 ? e : default);
            }
            return true;
        }

        /// <summary>Tira até a quantidade pedida de um espaço e devolve o que saiu.</summary>
        public EspacoItem RemoverDoEspaco(int indice, int quantidade)
        {
            if (!Existe(indice) || quantidade <= 0 || espacos[indice].Vazio) return default;
            EspacoItem e = espacos[indice];
            int tira = Math.Min(quantidade, e.quantidade);
            var saiu = new EspacoItem(e.id, tira, e.durabilidade);
            e.quantidade -= tira;
            Definir(indice, e.quantidade > 0 ? e : default);
            return saiu;
        }

        /// <summary>Move uma pilha: junta com a do mesmo item, ocupa o espaço vazio ou troca as duas de lugar.</summary>
        public bool Mover(int de, int para)
        {
            if (de == para || !Existe(de) || !Existe(para) || espacos[de].Vazio) return false;
            EspacoItem origem = espacos[de], destino = espacos[para];
            if (!destino.Vazio && Empilha(destino, origem.id, origem.durabilidade))
            {
                int cabe = Math.Min(origem.quantidade, regras(origem.id).pilhaMaxima - destino.quantidade);
                if (cabe <= 0) return false;
                destino.quantidade += cabe;
                origem.quantidade -= cabe;
                Definir(para, destino);
                Definir(de, origem.quantidade > 0 ? origem : default);
                return true;
            }
            Definir(para, origem);
            Definir(de, destino);
            return true;
        }

        /// <summary>Gasta um uso do item. Devolve true quando ele quebrou (e saiu do espaço).</summary>
        public bool GastarUso(int indice, out float restante)
        {
            restante = 1f;
            if (!Existe(indice) || espacos[indice].Vazio) return false;
            EspacoItem e = espacos[indice];
            int usos = regras(e.id).usos;
            if (usos <= 0) return false;
            // Meio uso de folga: a soma de frações em float não pode dar um uso a mais nem a menos.
            e.durabilidade -= 1f / usos;
            bool quebrou = e.durabilidade < 0.5f / usos;
            restante = quebrou ? 0f : e.durabilidade;
            Definir(indice, quebrou ? default : e);
            return quebrou;
        }

        /// <summary>Primeiro espaço com este item, ou -1. Entre iguais, o mais gasto (para usar até o fim).</summary>
        public int IndiceDe(string id)
        {
            int achado = -1;
            for (int i = 0; i < espacos.Count; i++)
            {
                if (espacos[i].Vazio || espacos[i].id != id) continue;
                if (achado < 0 || espacos[i].durabilidade < espacos[achado].durabilidade) achado = i;
            }
            return achado;
        }

        private List<EspacoItem> ordenados;

        /// <summary>
        /// Junta as pilhas e organiza os espaços a partir de <paramref name="inicio"/> (a barra fica como está).
        /// A ordem vem de quem chama; os vazios vão para o fim.
        /// </summary>
        public void Ordenar(Comparison<EspacoItem> ordem, int inicio = 0)
        {
            if (inicio < 0 || inicio >= espacos.Count) return;
            // A lista é reaproveitada: ordenar várias vezes seguidas não cria lixo.
            if (ordenados == null) ordenados = new List<EspacoItem>(espacos.Count);
            List<EspacoItem> itens = ordenados;
            itens.Clear();
            for (int i = inicio; i < espacos.Count; i++)
            {
                EspacoItem e = espacos[i];
                if (e.Vazio) continue;
                int maximo = regras(e.id).pilhaMaxima;
                for (int j = 0; j < itens.Count && e.quantidade > 0; j++)
                {
                    EspacoItem junto = itens[j];
                    if (!Empilha(junto, e.id, e.durabilidade) || junto.quantidade >= maximo) continue;
                    int cabe = Math.Min(e.quantidade, maximo - junto.quantidade);
                    junto.quantidade += cabe;
                    e.quantidade -= cabe;
                    itens[j] = junto;
                }
                if (e.quantidade > 0) itens.Add(e);
            }
            itens.Sort(ordem);
            for (int i = inicio; i < espacos.Count; i++)
                Definir(i, i - inicio < itens.Count ? itens[i - inicio] : default);
        }

        private bool Existe(int indice) => indice >= 0 && indice < espacos.Count;

        private static bool Empilha(in EspacoItem e, string id, float durabilidade) =>
            e.id == id && Math.Abs(e.durabilidade - durabilidade) < 0.001f;

        private void Definir(int indice, EspacoItem valor)
        {
            EspacoItem antes = espacos[indice];
            if (antes.Vazio && valor.Vazio) return;
            if (antes.id == valor.id && antes.quantidade == valor.quantidade && antes.durabilidade == valor.durabilidade) return;
            espacos[indice] = valor;
            EspacoMudou?.Invoke(indice);
        }

        private static EspacoItem Normalizar(EspacoItem e)
        {
            if (e.Vazio) return default;
            e.durabilidade = e.durabilidade <= 0f ? 1f : Limitar(e.durabilidade);
            return e;
        }

        private static float Limitar(float v) => v < 0f || float.IsNaN(v) ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>Transferências entre a mochila e um baú (V1-03). Nada se perde: o que não cabe fica onde estava.</summary>
    public static class TransferenciaItens
    {
        /// <summary>Passa a pilha inteira, ou o que couber. Devolve quantas unidades foram.</summary>
        public static int MoverPilha(RecipienteItens de, int indice, RecipienteItens para, int preferirDe = 0)
        {
            if (de == null || para == null || de == para || indice < 0 || indice >= de.Capacidade) return 0;
            EspacoItem e = de.Espaco(indice);
            if (e.Vazio || de.Regra(e.id).fixo) return 0;
            int foram = e.quantidade - para.Adicionar(e.id, e.quantidade, e.durabilidade, preferirDe);
            if (foram > 0) de.RemoverDoEspaco(indice, foram);
            return foram;
        }

        /// <summary>
        /// "Guardar iguais": passa só os itens que o destino já tem, a partir de <paramref name="inicio"/>
        /// (a barra do jogador não entra). Devolve quantas unidades foram.
        /// </summary>
        public static int GuardarIguais(RecipienteItens de, RecipienteItens para, int inicio = 0)
        {
            if (de == null || para == null || de == para) return 0;
            int total = 0;
            for (int i = Math.Max(0, inicio); i < de.Capacidade; i++)
            {
                EspacoItem e = de.Espaco(i);
                if (!e.Vazio && para.Quantidade(e.id) > 0) total += MoverPilha(de, i, para);
            }
            return total;
        }

        /// <summary>"Pegar tudo". Devolve quantas unidades foram.</summary>
        public static int PegarTudo(RecipienteItens de, RecipienteItens para, int preferirDe = 0)
        {
            if (de == null || para == null || de == para) return 0;
            int total = 0;
            for (int i = 0; i < de.Capacidade; i++) total += MoverPilha(de, i, para, preferirDe);
            return total;
        }
    }
}
