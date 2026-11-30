using System;
using System.Collections.Generic;
using Jogo.Core;

namespace Jogo.Itens
{
    /// <summary>
    /// A mochila do jogador (V1-03): barra de 8 + mochila de 20 espaços (até 28), com pilhas limitadas.
    /// <list type="bullet">
    /// <item><b>Espaços:</b> 0 a 7 são a barra; do 8 em diante, a mochila.</item>
    /// <item><b>Bolsa-chave:</b> projetos e peças de puzzle ficam à parte, sem limite, para a campanha nunca travar
    /// por falta de lugar.</item>
    /// <item><b>Sobras:</b> o que o jogo entrega (receita pronta, recompensa) e não cabe espera aqui e entra sozinho
    /// quando abre lugar. Coleta do mundo usa <see cref="TentarAdicionar"/> e não vai para as sobras: com a mochila
    /// cheia, o item fica no mundo. A sobra de um save antigo vai para baús (<see cref="MigracaoMochila"/>).</item>
    /// </list>
    /// </summary>
    public class Inventario
    {
        public const int EspacosBarra = 8;
        public const int EspacosMochila = 20;
        public const int MaximoExtras = 8;

        private List<PilhaItem> bolsaChave = new List<PilhaItem>();
        private List<PilhaItem> sobras = new List<PilhaItem>();
        private readonly Func<string, RegraItem> regras;
        private bool guardandoSobras;

        /// <summary>Os espaços da barra e da mochila. Muda de objeto ao carregar (ver <see cref="Recarregado"/>).</summary>
        public RecipienteItens Espacos { get; private set; }
        /// <summary>Itens-chave, sem limite.</summary>
        public IReadOnlyList<PilhaItem> BolsaChave => bolsaChave;
        /// <summary>O que espera lugar na mochila.</summary>
        public IReadOnlyList<PilhaItem> Sobras => sobras;

        /// <summary>Avisa quando qualquer quantidade muda (a HUD usa para se atualizar).</summary>
        public event Action Mudou;
        /// <summary>Avisa o índice do espaço que mudou.</summary>
        public event Action<int> EspacoMudou;
        /// <summary>A mochila inteira foi trocada (save carregado): redesenhe tudo.</summary>
        public event Action Recarregado;

        public Inventario() : this(RegrasItens.DoBanco) { }

        public Inventario(Func<string, RegraItem> regras)
        {
            this.regras = regras ?? throw new ArgumentNullException(nameof(regras));
            UsarEspacos(new List<EspacoItem>(), 0);
        }

        /// <summary>
        /// Liga a mochila às listas do save (o que muda aqui já está no save). Saves até a v3 trazem a lista antiga
        /// sem limite: ela é distribuída nos espaços, e o que não couber vai para as sobras. Nada se perde.
        /// </summary>
        public void Vincular(EstadoJogo estado)
        {
            if (estado == null) throw new ArgumentNullException(nameof(estado));
            estado.mochila = estado.mochila ?? new List<EspacoItem>();
            estado.bolsaChave = estado.bolsaChave ?? new List<PilhaItem>();
            estado.sobras = estado.sobras ?? new List<PilhaItem>();
            bolsaChave = estado.bolsaChave;
            sobras = estado.sobras;
            UsarEspacos(estado.mochila, estado.espacosExtras);
            if (estado.inventario != null && estado.inventario.Count > 0)
            {
                foreach (PilhaItem antiga in estado.inventario) AdicionarSemAvisar(antiga.id, antiga.quantidade);
                estado.inventario.Clear();
            }
            GuardarSobras();
            Recarregado?.Invoke();
            Mudou?.Invoke();
        }

        /// <summary>Espaços comprados com expansões (0 a 8). Nunca diminui.</summary>
        public void Ampliar(int extras)
        {
            emOperacao++;
            try
            {
                Espacos.Ampliar(EspacosBarra + EspacosMochila + Math.Max(0, Math.Min(extras, MaximoExtras)));
                GuardarSobras();
                Mudou?.Invoke();
            }
            finally { emOperacao--; }
        }

        /// <summary>Total que o jogador tem: espaços, bolsa-chave e sobras.</summary>
        public int Quantidade(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            return Espacos.Quantidade(id) + Quanto(bolsaChave, id) + Quanto(sobras, id);
        }

        public bool Tem(string id, int quantidade = 1) => Quantidade(id) >= quantidade;

        /// <summary>Quantas unidades cabem agora, sem usar as sobras.</summary>
        public int CabeQuantos(string id) => string.IsNullOrEmpty(id) ? 0
            : regras(id).chave ? int.MaxValue : Espacos.CabeQuantos(id);

        /// <summary>
        /// Entrega ao jogador sem nunca perder nada: o que não cabe fica nas sobras. Devolve quanto foi para elas.
        /// Use para receitas prontas, recompensas e puzzles.
        /// </summary>
        public int Adicionar(string id, int quantidade = 1)
        {
            if (string.IsNullOrEmpty(id) || quantidade <= 0) return 0;
            int naSobra = AdicionarSemAvisar(id, quantidade);
            Mudou?.Invoke();
            return naSobra;
        }

        /// <summary>
        /// Coleta do mundo ou de um baú: guarda só o que cabe e devolve o que NÃO coube (quem chamou deixa o resto
        /// onde estava).
        /// </summary>
        public int TentarAdicionar(string id, int quantidade = 1, float durabilidade = 1f)
        {
            emOperacao++;
            try
            {
                if (string.IsNullOrEmpty(id) || quantidade <= 0) return 0;
                if (regras(id).chave)
                {
                    Somar(bolsaChave, id, quantidade);
                    Mudou?.Invoke();
                    return 0;
                }
                int resto = Espacos.Adicionar(id, quantidade, durabilidade, PrimeiroEspaco(id));
                if (resto < quantidade) Mudou?.Invoke();
                return resto;
            }
            finally { emOperacao--; }
        }

        /// <summary>Tira a quantidade pedida: primeiro das sobras, depois dos espaços e da bolsa-chave. Tudo ou nada.</summary>
        public bool Remover(string id, int quantidade = 1)
        {
            emOperacao++;
            try
            {
                if (quantidade <= 0 || !Tem(id, quantidade)) return false;
                quantidade -= Tirar(sobras, id, quantidade);
                int dosEspacos = Math.Min(quantidade, Espacos.Quantidade(id));
                if (dosEspacos > 0)
                {
                    Espacos.Remover(id, dosEspacos);
                    quantidade -= dosEspacos;
                }
                if (quantidade > 0) Tirar(bolsaChave, id, quantidade);
                GuardarSobras();
                Mudou?.Invoke();
                return true;
            }
            finally { emOperacao--; }
        }

        /// <summary>
        /// Gasta um uso da ferramenta (a mais gasta, se houver várias). Devolve true quando ela quebrou.
        /// <paramref name="restante"/> vai de 0 a 1 e serve para o aviso antes de quebrar.
        /// </summary>
        public bool GastarUso(string id, out float restante)
        {
            emOperacao++;
            try
            {
                restante = 1f;
                int indice = Espacos.IndiceDe(id);
                if (indice < 0) return false;
                bool quebrou = Espacos.GastarUso(indice, out restante);
                if (!quebrou) return false;
                GuardarSobras();
                Mudou?.Invoke();
                return true;
            }
            finally { emOperacao--; }
        }

        /// <summary>Tenta pôr as sobras na mochila (a tela chama depois de mexer nos espaços ou num baú).</summary>
        public void GuardarSobras()
        {
            emOperacao++;
            try
            {
                if (guardandoSobras || sobras.Count == 0) return;
                guardandoSobras = true;
                bool mudou = false;
                for (int i = sobras.Count - 1; i >= 0; i--)
                {
                    PilhaItem pilha = sobras[i];
                    int resto = Espacos.Adicionar(pilha.id, pilha.quantidade, 1f, PrimeiroEspaco(pilha.id));
                    if (resto == pilha.quantidade) continue;
                    mudou = true;
                    if (resto > 0) sobras[i] = new PilhaItem(pilha.id, resto);
                    else sobras.RemoveAt(i);
                }
                guardandoSobras = false;
                if (mudou) Mudou?.Invoke();
            }
            finally { emOperacao--; }
        }

        /// <summary>Dá para fabricar com a mochila e os baús próximos?</summary>
        public bool TemIngredientes(ReceitaDefinicao receita)
        {
            foreach (Ingrediente ingrediente in receita.ingredientes)
            {
                if (QuantidadeComBaus(ingrediente.id) < ingrediente.quantidade) return false;
            }
            return true;
        }

        // ---------- Baús próximos (fabricar e construir também usam o que está neles) ----------

        private readonly List<RecipienteItens> baus = new List<RecipienteItens>(8);

        /// <summary>Troca a lista de baús perto do jogador. Não faz nada (nem avisa) se ela for a mesma.</summary>
        public void DefinirBausProximos(List<RecipienteItens> proximos)
        {
            bool igual = proximos != null ? proximos.Count == baus.Count : baus.Count == 0;
            for (int i = 0; igual && i < baus.Count; i++) igual = ReferenceEquals(baus[i], proximos[i]);
            if (igual) return;
            for (int i = 0; i < baus.Count; i++) baus[i].EspacoMudou -= AvisarBau;
            baus.Clear();
            if (proximos != null) baus.AddRange(proximos);
            for (int i = 0; i < baus.Count; i++) baus[i].EspacoMudou += AvisarBau;
            Mudou?.Invoke();
        }

        /// <summary>Total na mochila e nos baús próximos.</summary>
        public int QuantidadeComBaus(string id)
        {
            int total = Quantidade(id);
            for (int i = 0; i < baus.Count; i++) total += baus[i].Quantidade(id);
            return total;
        }

        /// <summary>Gasta primeiro o que está na mochila e depois o dos baús próximos. Tudo ou nada.</summary>
        public bool RemoverComBaus(string id, int quantidade)
        {
            if (quantidade <= 0 || QuantidadeComBaus(id) < quantidade) return false;
            int daMochila = Math.Min(quantidade, Quantidade(id));
            if (daMochila > 0) Remover(id, daMochila);
            quantidade -= daMochila;
            for (int i = 0; i < baus.Count && quantidade > 0; i++)
            {
                int doBau = Math.Min(quantidade, baus[i].Quantidade(id));
                if (doBau > 0 && baus[i].Remover(id, doBau)) quantidade -= doBau;
            }
            return true;
        }

        private void AvisarBau(int indice) => Mudou?.Invoke();

        /// <summary>Total de cada item, somando espaços, bolsa-chave e sobras (cópia segura para percorrer).</summary>
        public List<PilhaItem> ParaSalvar()
        {
            var lista = new List<PilhaItem>();
            for (int i = 0; i < Espacos.Capacidade; i++)
            {
                EspacoItem e = Espacos.Espaco(i);
                if (!e.Vazio) Somar(lista, e.id, e.quantidade);
            }
            foreach (PilhaItem pilha in bolsaChave) Somar(lista, pilha.id, pilha.quantidade);
            foreach (PilhaItem pilha in sobras) Somar(lista, pilha.id, pilha.quantidade);
            return lista;
        }

        /// <summary>Troca tudo pelos itens da lista (testes e cenas sem save).</summary>
        public void Carregar(List<PilhaItem> lista)
        {
            bolsaChave = new List<PilhaItem>();
            sobras = new List<PilhaItem>();
            UsarEspacos(new List<EspacoItem>(), 0);
            if (lista != null)
                foreach (PilhaItem pilha in lista) AdicionarSemAvisar(pilha.id, pilha.quantidade);
            Recarregado?.Invoke();
            Mudou?.Invoke();
        }

        private void UsarEspacos(List<EspacoItem> lista, int extras)
        {
            if (Espacos != null) Espacos.EspacoMudou -= AvisarEspaco;
            int capacidade = EspacosBarra + EspacosMochila + Math.Max(0, Math.Min(extras, MaximoExtras));
            Espacos = new RecipienteItens(lista, capacidade, regras);
            Espacos.EspacoMudou += AvisarEspaco;
        }

        // Dentro de uma operação da própria mochila, o aviso geral sai uma vez só, no fim dela.
        private int emOperacao;

        private void AvisarEspaco(int indice)
        {
            EspacoMudou?.Invoke(indice);
            if (emOperacao == 0) Mudou?.Invoke(); // moveu direto entre espaços ou para um baú
        }

        /// <summary>Guarda e devolve quanto foi para as sobras.</summary>
        private int AdicionarSemAvisar(string id, int quantidade)
        {
            emOperacao++;
            try
            {
                if (string.IsNullOrEmpty(id) || quantidade <= 0) return 0;
                if (regras(id).chave)
                {
                    Somar(bolsaChave, id, quantidade);
                    return 0;
                }
                int resto = Espacos.Adicionar(id, quantidade, 1f, PrimeiroEspaco(id));
                if (resto > 0) Somar(sobras, id, resto);
                return resto;
            }
            finally { emOperacao--; }
        }

        /// <summary>Ferramentas e armas procuram lugar primeiro na barra; o resto, na mochila.</summary>
        private int PrimeiroEspaco(string id) => regras(id).barra ? 0 : EspacosBarra;

        private static int Quanto(List<PilhaItem> lista, string id)
        {
            for (int i = 0; i < lista.Count; i++) if (lista[i].id == id) return lista[i].quantidade;
            return 0;
        }

        private static void Somar(List<PilhaItem> lista, string id, int quantidade)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (lista[i].id != id) continue;
                lista[i] = new PilhaItem(id, lista[i].quantidade + quantidade);
                return;
            }
            lista.Add(new PilhaItem(id, quantidade));
        }

        private static int Tirar(List<PilhaItem> lista, string id, int quantidade)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (lista[i].id != id) continue;
                int tira = Math.Min(quantidade, lista[i].quantidade);
                if (tira == lista[i].quantidade) lista.RemoveAt(i);
                else lista[i] = new PilhaItem(id, lista[i].quantidade - tira);
                return tira;
            }
            return 0;
        }
    }
}
