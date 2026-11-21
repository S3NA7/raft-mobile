using System;
using System.Collections.Generic;
using Jogo.Core;

namespace Jogo.Itens
{
    /// <summary>Inventário em dados puros: id do item → quantidade. Sem limite de espaço por enquanto.</summary>
    public class Inventario
    {
        private readonly Dictionary<string, int> itens = new Dictionary<string, int>();

        /// <summary>Avisa quando qualquer quantidade muda (a HUD usa para se atualizar).</summary>
        public event Action Mudou;

        public int Quantidade(string id)
        {
            return id != null && itens.TryGetValue(id, out int quantidade) ? quantidade : 0;
        }

        public bool Tem(string id, int quantidade = 1) => Quantidade(id) >= quantidade;

        public void Adicionar(string id, int quantidade = 1)
        {
            if (string.IsNullOrEmpty(id) || quantidade <= 0) return;
            itens[id] = Quantidade(id) + quantidade;
            Mudou?.Invoke();
        }

        public bool Remover(string id, int quantidade = 1)
        {
            if (!Tem(id, quantidade)) return false;
            int resto = Quantidade(id) - quantidade;
            if (resto > 0) itens[id] = resto;
            else itens.Remove(id);
            Mudou?.Invoke();
            return true;
        }

        public bool TemIngredientes(ReceitaDefinicao receita)
        {
            foreach (Ingrediente ingrediente in receita.ingredientes)
            {
                if (!Tem(ingrediente.id, ingrediente.quantidade)) return false;
            }
            return true;
        }

        /// <summary>Cópia da lista de itens (segura para percorrer enquanto o inventário muda).</summary>
        public List<PilhaItem> ParaSalvar()
        {
            var lista = new List<PilhaItem>();
            foreach (KeyValuePair<string, int> par in itens) lista.Add(new PilhaItem(par.Key, par.Value));
            return lista;
        }

        public void Carregar(List<PilhaItem> lista)
        {
            itens.Clear();
            if (lista != null)
            {
                foreach (PilhaItem pilha in lista)
                {
                    if (!string.IsNullOrEmpty(pilha.id) && pilha.quantidade > 0) itens[pilha.id] = pilha.quantidade;
                }
            }
            Mudou?.Invoke();
        }
    }
}
