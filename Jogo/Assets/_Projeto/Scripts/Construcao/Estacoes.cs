using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// O que cada estação faz: o texto do botão Usar, a ação ao usar e o que acontece
    /// com o passar do tempo. Tudo trabalha só com os dados (<see cref="DadosEstacao"/>).
    /// </summary>
    public static class Estacoes
    {
        // A grelha assa o primeiro destes que o jogador tiver (o mais nutritivo primeiro).
        private static readonly string[] Crus = { "carne_tubarao", "peixe_cru", "batata" };

        private static string Assado(string cru)
        {
            switch (cru)
            {
                case "carne_tubarao": return "carne_tubarao_assada";
                case "peixe_cru": return "peixe_assado";
                default: return "batata_assada";
            }
        }

        private static string PrimeiroCru(Inventario inventario)
        {
            foreach (string cru in Crus)
            {
                if (inventario.Tem(cru)) return cru;
            }
            return null;
        }

        // ---------- Tempo ----------

        public static void Atualizar(Jangada jangada, DadosEstacao estacao, float dt)
        {
            if (estacao.Ocupada && estacao.tempoRestante > 0f)
            {
                estacao.tempoRestante = Mathf.Max(0f, estacao.tempoRestante - dt);
            }
            if (estacao.tipo == "rede") ColetarComRede(jangada, estacao);
        }

        private static void ColetarComRede(Jangada jangada, DadosEstacao rede)
        {
            Balanceamento b = Balanceamento.Atual;
            if (rede.TotalGuardado >= b.capacidadeRede) return;

            Vector3 ponto = jangada.PontoDaRede(rede);
            float raio2 = b.raioRede * b.raioRede;
            for (int i = ItemFlutuante.Todos.Count - 1; i >= 0; i--)
            {
                ItemFlutuante item = ItemFlutuante.Todos[i];
                if (item.Preso || !item.Boiando || item.Definicao == null) continue;
                Vector3 diferenca = item.transform.position - ponto;
                diferenca.y = 0f;
                if (diferenca.sqrMagnitude > raio2) continue;

                item.Preso = true; // ninguém mais pega neste quadro
                Guardar(rede, item.Definicao.id, item.Quantidade);
                item.Devolver(); // volta para o pool
                if (rede.TotalGuardado >= b.capacidadeRede) return;
            }
        }

        private static void Guardar(DadosEstacao estacao, string id, int quantidade)
        {
            for (int i = 0; i < estacao.guardado.Count; i++)
            {
                if (estacao.guardado[i].id != id) continue;
                PilhaItem pilha = estacao.guardado[i];
                pilha.quantidade += quantidade;
                estacao.guardado[i] = pilha;
                return;
            }
            estacao.guardado.Add(new PilhaItem(id, quantidade));
        }

        // ---------- Botão Usar ----------

        public static string Rotulo(DadosEstacao estacao, Inventario inventario)
        {
            switch (estacao.tipo)
            {
                case "purificador":
                    if (estacao.Pronta) return "Pegar copo de água";
                    if (estacao.Ocupada) return "Purificando... " + Mathf.CeilToInt(estacao.tempoRestante) + "s";
                    return "Purificar água (1 Copo + 1 Tábua)";

                case "grelha":
                    if (estacao.Pronta) return "Pegar " + BancoItens.Nome(estacao.produzindo);
                    if (estacao.Ocupada) return "Assando... " + Mathf.CeilToInt(estacao.tempoRestante) + "s";
                    string cru = PrimeiroCru(inventario);
                    return cru != null ? "Assar " + BancoItens.Nome(cru) + " (+1 Tábua)" : "Grelha (sem comida crua)";

                case "horta":
                    if (estacao.Pronta) return "Colher batatas";
                    if (estacao.Ocupada) return "Crescendo... " + Mathf.CeilToInt(estacao.tempoRestante) + "s";
                    return "Plantar batata";

                case "rede":
                    int total = estacao.TotalGuardado;
                    return total > 0 ? $"Esvaziar rede ({total})" : null;

                case "vela":
                    return estacao.ativa ? "Baixar vela" : "Içar vela";

                case "cama":
                    return CicloDia.EhNoite(Partida.Instancia.Estado.horaDoDia) ? "Dormir" : "Cama";
            }
            return null;
        }

        public static void Interagir(Jangada jangada, DadosEstacao estacao, Partida partida)
        {
            Inventario inventario = partida.Inventario;
            Balanceamento b = Balanceamento.Atual;

            switch (estacao.tipo)
            {
                case "purificador":
                case "grelha":
                case "horta":
                    if (estacao.Pronta)
                    {
                        int quantidade = estacao.tipo == "horta" ? b.colheitaHorta : 1;
                        partida.Dar(estacao.produzindo, quantidade);
                        estacao.produzindo = "";
                        return;
                    }
                    if (estacao.Ocupada) return;
                    Iniciar(estacao, partida, inventario, b);
                    return;

                case "rede":
                    foreach (PilhaItem pilha in estacao.guardado) partida.Coletar(BancoItens.Item(pilha.id), pilha.quantidade);
                    estacao.guardado.Clear();
                    return;

                case "vela":
                    estacao.ativa = !estacao.ativa;
                    // Ao içar, a vela vira para onde o jogador está olhando.
                    if (estacao.ativa) estacao.angulo = partida.Jogador.Yaw;
                    return;

                case "cama":
                    partida.DefinirCama(new Vector2Int(estacao.x, estacao.z));
                    partida.Dormir();
                    return;
            }
        }

        private static void Iniciar(DadosEstacao estacao, Partida partida, Inventario inventario, Balanceamento b)
        {
            switch (estacao.tipo)
            {
                case "purificador":
                    if (!inventario.Tem("copo") || !inventario.Tem("tabua"))
                    {
                        partida.Avisar("Precisa de 1 Copo vazio e 1 Tábua");
                        return;
                    }
                    inventario.Remover("copo");
                    inventario.Remover("tabua");
                    estacao.produzindo = "copo_agua";
                    estacao.tempoRestante = b.tempoPurificar;
                    return;

                case "grelha":
                    string cru = PrimeiroCru(inventario);
                    if (cru == null || !inventario.Tem("tabua"))
                    {
                        partida.Avisar(cru == null ? "Nada cru para assar" : "Precisa de 1 Tábua");
                        return;
                    }
                    inventario.Remover(cru);
                    inventario.Remover("tabua");
                    estacao.produzindo = Assado(cru);
                    estacao.tempoRestante = b.tempoAssar;
                    return;

                case "horta":
                    if (!inventario.Remover("batata"))
                    {
                        partida.Avisar("Precisa de 1 Batata crua");
                        return;
                    }
                    estacao.produzindo = "batata";
                    estacao.tempoRestante = b.tempoHorta;
                    return;
            }
        }
    }
}
