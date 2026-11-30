using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Modos de dificuldade previstos na V3-04 do Plano-evolucao.md.</summary>
    public enum ModoDificuldade
    {
        Normal = 0,
        Tranquilo = 1,
        Dificil = 2,
    }

    /// <summary>
    /// Multiplicadores aplicados ao <see cref="Balanceamento"/> e fração de perda ao desmaiar (V3-04).
    /// No modo Normal, todo multiplicador vale 1 e a perda vale 0 (jogo idêntico ao padrão).
    /// </summary>
    [Serializable]
    public struct MultiplicadoresDificuldade
    {
        [Min(0.01f)]
        [Tooltip("Multiplicador na queda da fome por minuto (1 = padrão).")]
        public float fome;

        [Min(0.01f)]
        [Tooltip("Multiplicador na queda da sede por minuto (1 = padrão).")]
        public float sede;

        [Min(0.01f)]
        [Tooltip("Multiplicador no dano recebido pelo jogador e pela jangada (1 = padrão).")]
        public float dano;

        [Min(0.01f)]
        [Tooltip("Multiplicador na severidade do calor: sede extra em zona quente e dano térmico (1 = padrão).")]
        public float calor;

        [Min(0.01f)]
        [Tooltip("Multiplicador na frequência de encontros: > 1 reduz os intervalos entre encontros (1 = padrão).")]
        public float frequenciaEncontros;

        [Range(0f, 1f)]
        [Tooltip("Fração dos itens da mochila perdidos ao desmaiar (0 = sem perda).")]
        public float fracaoPerdaMochilaAoDesmaiar;

        public static MultiplicadoresDificuldade Padrao => new MultiplicadoresDificuldade
        {
            fome = 1f,
            sede = 1f,
            dano = 1f,
            calor = 1f,
            frequenciaEncontros = 1f,
            fracaoPerdaMochilaAoDesmaiar = 0f,
        };
    }

    /// <summary>
    /// Configuração dos três modos de dificuldade (V3-04), para viver num ScriptableObject
    /// (como o <see cref="Balanceamento"/>) e ser entregue a <see cref="LogicaDificuldade"/>.
    /// </summary>
    [Serializable]
    public struct ConfiguracaoDificuldade
    {
        public MultiplicadoresDificuldade tranquilo;
        public MultiplicadoresDificuldade normal;
        public MultiplicadoresDificuldade dificil;

        /// <summary>
        /// Valores iniciais da V3-04. Os números marcados como PROPOSTA não foram fixados no
        /// Plano-evolucao.md nem no GDD.md e podem ser ajustados no asset Balanceamento.
        /// </summary>
        public static ConfiguracaoDificuldade Padrao => new ConfiguracaoDificuldade
        {
            tranquilo = new MultiplicadoresDificuldade
            {
                // Plano V3-04: fome e sede 50% mais lentas, metade do dano, sem perda de itens.
                fome = 0.5f,
                sede = 0.5f,
                dano = 0.5f,
                calor = 1f,
                frequenciaEncontros = 1f,
                fracaoPerdaMochilaAoDesmaiar = 0f,
            },
            normal = MultiplicadoresDificuldade.Padrao,
            dificil = new MultiplicadoresDificuldade
            {
                // PROPOSTA (plano diz apenas "calor e fome mais duros"): +25% de queda na fome.
                fome = 1.25f,
                // Plano V3-04 cita "calor e fome mais duros" sem alterar sede base fora do calor.
                sede = 1f,
                // Plano V3-04: dano +35%.
                dano = 1.35f,
                // PROPOSTA (plano diz apenas "calor e fome mais duros"): +25% no efeito do calor.
                calor = 1.25f,
                // PROPOSTA (plano diz apenas "encontros mais frequentes"): intervalos divididos por 1,3 (~23% menores).
                frequenciaEncontros = 1.3f,
                // PROPOSTA (plano diz apenas "perda parcial da mochila ao desmaiar"): 25% das unidades na mochila.
                fracaoPerdaMochilaAoDesmaiar = 0.25f,
            },
        };
    }

    /// <summary>
    /// Visão calculada (sem mutar o <see cref="Balanceamento"/>) dos números afetados pela V3-04.
    /// No modo Normal, cada campo é idêntico ao do <see cref="Balanceamento"/> original.
    /// </summary>
    public struct BalanceamentoComDificuldade
    {
        public float fomePorMinuto;
        public float sedePorMinuto;
        public float danoSemComidaOuAgua;
        public float danoMordidaJogador;
        public float danoMordidaJangada;
        public float primeiroAtaqueTubarao;
        public float intervaloAtaqueMinimoTubarao;
        public float intervaloAtaqueMaximoTubarao;
        public float fracaoPerdaMochilaAoDesmaiar;
    }

    /// <summary>
    /// Regras puras de dificuldade (V3-04): modos, conversão segura do save, troca no meio da partida,
    /// combinação com <see cref="EscalaCoop"/> sem multiplicar duas vezes, avanço independente de fps e
    /// perda parcial da mochila ao desmaiar. Zero alocação por quadro.
    /// </summary>
    public static class LogicaDificuldade
    {
        public const string IdTranquilo = "tranquilo";
        public const string IdNormal = "normal";
        public const string IdDificil = "dificil";
        public const string IdPadrao = IdNormal;

        /// <summary>Valor desconhecido no save (vazio, nulo, antigo ou inválido) vira o padrão Normal.</summary>
        public static ModoDificuldade LerDoSave(string idSalvo)
        {
            if (string.Equals(idSalvo, IdTranquilo, StringComparison.OrdinalIgnoreCase)) return ModoDificuldade.Tranquilo;
            if (string.Equals(idSalvo, IdDificil, StringComparison.OrdinalIgnoreCase)) return ModoDificuldade.Dificil;
            return ModoDificuldade.Normal;
        }

        public static ModoDificuldade LerDoEstado(EstadoJogo estado) =>
            estado != null ? LerDoSave(estado.dificuldade) : ModoDificuldade.Normal;

        public static string ParaId(ModoDificuldade modo)
        {
            switch (modo)
            {
                case ModoDificuldade.Tranquilo: return IdTranquilo;
                case ModoDificuldade.Dificil: return IdDificil;
                default: return IdNormal;
            }
        }

        public static string NormalizarId(string idSalvo) => ParaId(LerDoSave(idSalvo));

        public static string ChaveNome(ModoDificuldade modo)
        {
            switch (modo)
            {
                case ModoDificuldade.Tranquilo: return "dificuldade.tranquilo";
                case ModoDificuldade.Dificil: return "dificuldade.dificil";
                default: return "dificuldade.normal";
            }
        }

        public static string ChaveDescricao(ModoDificuldade modo)
        {
            switch (modo)
            {
                case ModoDificuldade.Tranquilo: return "dificuldade.tranquilo_desc";
                case ModoDificuldade.Dificil: return "dificuldade.dificil_desc";
                default: return "dificuldade.normal_desc";
            }
        }

        public static bool EhModoValido(ModoDificuldade modo) =>
            modo == ModoDificuldade.Tranquilo || modo == ModoDificuldade.Normal || modo == ModoDificuldade.Dificil;

        /// <summary>
        /// Decisão da V3-04: durante um save em andamento, só pode trocar entre Tranquilo e Normal.
        /// Sair do Difícil ou entrar nele no meio da partida é barrado.
        /// </summary>
        public static bool PodeTrocarEmPartida(ModoDificuldade atual, ModoDificuldade destino)
        {
            if (!EhModoValido(atual) || !EhModoValido(destino)) return false;
            if (atual == destino) return true;
            return (atual == ModoDificuldade.Tranquilo || atual == ModoDificuldade.Normal)
                && (destino == ModoDificuldade.Tranquilo || destino == ModoDificuldade.Normal);
        }

        /// <summary>
        /// Troca apenas a dificuldade salva no <see cref="EstadoJogo"/> se permitido.
        /// Não cura, não mata e não altera fome, sede, vida ou itens já existentes no jogador:
        /// só muda o que acontece depois da troca.
        /// </summary>
        public static bool TentarTrocarEmPartida(EstadoJogo estado, ModoDificuldade destino)
        {
            if (estado == null) return false;
            ModoDificuldade atual = LerDoSave(estado.dificuldade);
            if (!PodeTrocarEmPartida(atual, destino)) return false;
            estado.dificuldade = ParaId(destino);
            return true;
        }

        /// <summary>
        /// Garante que nenhum multiplicador seja zero, negativo, NaN ou infinito.
        /// Para o modo Normal, garante neutralidade se algum campo vier inválido.
        /// </summary>
        public static float SanitizarMultiplicador(float valor, float reserva = 1f)
        {
            float padraoSeguro = float.IsNaN(reserva) || float.IsInfinity(reserva) || reserva <= 0f ? 1f : reserva;
            if (float.IsNaN(valor) || float.IsInfinity(valor) || valor <= 0f) return padraoSeguro;
            return valor;
        }

        public static float SanitizarFracaoPerda(float valor, float reserva = 0f)
        {
            float padraoSeguro = float.IsNaN(reserva) || float.IsInfinity(reserva) ? 0f : Mathf.Clamp01(reserva);
            if (float.IsNaN(valor) || float.IsInfinity(valor) || valor < 0f) return padraoSeguro;
            return valor > 1f ? 1f : valor;
        }

        public static MultiplicadoresDificuldade ObterMultiplicadores(ModoDificuldade modo, in ConfiguracaoDificuldade config)
        {
            ConfiguracaoDificuldade padrao = ConfiguracaoDificuldade.Padrao;
            switch (modo)
            {
                case ModoDificuldade.Tranquilo:
                    return Sanitizar(in config.tranquilo, in padrao.tranquilo);
                case ModoDificuldade.Dificil:
                    return Sanitizar(in config.dificil, in padrao.dificil);
                default:
                    return Sanitizar(in config.normal, in padrao.normal);
            }
        }

        private static MultiplicadoresDificuldade Sanitizar(in MultiplicadoresDificuldade brutos, in MultiplicadoresDificuldade reserva)
        {
            return new MultiplicadoresDificuldade
            {
                fome = SanitizarMultiplicador(brutos.fome, reserva.fome),
                sede = SanitizarMultiplicador(brutos.sede, reserva.sede),
                dano = SanitizarMultiplicador(brutos.dano, reserva.dano),
                calor = SanitizarMultiplicador(brutos.calor, reserva.calor),
                frequenciaEncontros = SanitizarMultiplicador(brutos.frequenciaEncontros, reserva.frequenciaEncontros),
                fracaoPerdaMochilaAoDesmaiar = SanitizarFracaoPerda(brutos.fracaoPerdaMochilaAoDesmaiar, reserva.fracaoPerdaMochilaAoDesmaiar),
            };
        }

        /// <summary>
        /// Calcula uma visão dos campos do <see cref="Balanceamento"/> ajustados pela dificuldade,
        /// sem alterar o ScriptableObject original (evita multiplicar duas vezes).
        /// </summary>
        public static BalanceamentoComDificuldade CalcularBalanceamento(
            Balanceamento baseBalanceamento,
            ModoDificuldade modo,
            in ConfiguracaoDificuldade config)
        {
            MultiplicadoresDificuldade m = ObterMultiplicadores(modo, in config);
            if (baseBalanceamento == null)
            {
                return new BalanceamentoComDificuldade
                {
                    fracaoPerdaMochilaAoDesmaiar = m.fracaoPerdaMochilaAoDesmaiar,
                };
            }

            return new BalanceamentoComDificuldade
            {
                fomePorMinuto = EscalarNaoNegativo(baseBalanceamento.fomePorMinuto, m.fome),
                sedePorMinuto = EscalarNaoNegativo(baseBalanceamento.sedePorMinuto, m.sede),
                danoSemComidaOuAgua = EscalarNaoNegativo(baseBalanceamento.danoSemComidaOuAgua, m.dano),
                danoMordidaJogador = EscalarNaoNegativo(baseBalanceamento.danoMordidaJogador, m.dano),
                danoMordidaJangada = EscalarNaoNegativo(baseBalanceamento.danoMordidaJangada, m.dano),
                primeiroAtaqueTubarao = (float)AjustarIntervaloEncontro(baseBalanceamento.primeiroAtaque, m.frequenciaEncontros),
                intervaloAtaqueMinimoTubarao = (float)AjustarIntervaloEncontro(baseBalanceamento.intervaloAtaqueMinimo, m.frequenciaEncontros),
                intervaloAtaqueMaximoTubarao = (float)AjustarIntervaloEncontro(baseBalanceamento.intervaloAtaqueMaximo, m.frequenciaEncontros),
                fracaoPerdaMochilaAoDesmaiar = m.fracaoPerdaMochilaAoDesmaiar,
            };
        }

        /// <summary>
        /// Combina o multiplicador de dificuldade com uma <see cref="EscalaCoop"/> em uma única etapa,
        /// sanitizando valores inválidos (inclusive zero na EscalaCoop). Com 1 jogador retorna apenas o
        /// multiplicador de dificuldade; no modo Normal retorna apenas a EscalaCoop.
        /// </summary>
        public static float CombinarComEscalaCoop(float multiplicadorDificuldade, EscalaCoop escalaCoop, int quantidadeJogadores)
        {
            float dif = SanitizarMultiplicador(multiplicadorDificuldade);
            float coop = escalaCoop != null ? SanitizarMultiplicador(escalaCoop.Multiplicador(quantidadeJogadores)) : 1f;
            double produto = (double)dif * coop;
            if (double.IsNaN(produto) || produto <= 0d) return 1f;
            return produto >= float.MaxValue ? float.MaxValue : (float)produto;
        }

        /// <summary>
        /// Aplica dificuldade e <see cref="EscalaCoop"/> sobre o <paramref name="valorBase"/> uma única vez.
        /// Nunca passe um valor que já tenha sido escalado antes.
        /// </summary>
        public static float AplicarEscalaCombinada(float valorBase, float multiplicadorDificuldade, EscalaCoop escalaCoop, int quantidadeJogadores)
        {
            if (float.IsNaN(valorBase) || float.IsInfinity(valorBase) || valorBase <= 0f) return 0f;
            float fator = CombinarComEscalaCoop(multiplicadorDificuldade, escalaCoop, quantidadeJogadores);
            double resultado = (double)valorBase * fator;
            if (double.IsNaN(resultado) || resultado <= 0d) return 0f;
            return resultado >= float.MaxValue ? float.MaxValue : (float)resultado;
        }

        public static int AplicarEscalaCombinadaInteira(
            int valorBase,
            float multiplicadorDificuldade,
            EscalaCoop escalaCoop,
            int quantidadeJogadores,
            int minimo = 1)
        {
            if (valorBase <= 0) return 0;
            float escalado = AplicarEscalaCombinada(valorBase, multiplicadorDificuldade, escalaCoop, quantidadeJogadores);
            if (escalado >= int.MaxValue) return int.MaxValue;
            int arredondado = Mathf.RoundToInt(escalado);
            return arredondado < minimo ? minimo : arredondado;
        }

        public static float SanitizarDt(float dt) =>
            dt > 0f && !float.IsNaN(dt) && !float.IsInfinity(dt) ? dt : 0f;

        public static double SanitizarDt(double dt) =>
            dt > 0d && !double.IsNaN(dt) && !double.IsInfinity(dt) ? dt : 0d;

        /// <summary>
        /// Avança fome ou sede com resultado consistente entre 30 fps e 60 fps e seguro para dt inválido ou enorme.
        /// </summary>
        public static float AvancarNecessidade(
            float atual,
            float taxaPorMinutoBase,
            float multiplicadorDificuldade,
            float dt,
            float maximo = 100f,
            float multiplicadorExtra = 1f)
        {
            if (float.IsNaN(maximo) || float.IsInfinity(maximo) || maximo <= 0f) maximo = 100f;
            if (float.IsNaN(atual) || float.IsInfinity(atual) || atual <= 0f) return 0f;
            if (atual > maximo) atual = maximo;

            float dtSeguro = SanitizarDt(dt);
            if (dtSeguro <= 0f) return atual;
            if (float.IsNaN(taxaPorMinutoBase) || float.IsInfinity(taxaPorMinutoBase) || taxaPorMinutoBase <= 0f) return atual;

            float mult = SanitizarMultiplicador(multiplicadorDificuldade);
            float extra = SanitizarMultiplicador(multiplicadorExtra);
            double consumo = ((double)taxaPorMinutoBase / 60d) * mult * extra * dtSeguro;
            if (double.IsNaN(consumo) || consumo <= 0d) return atual;
            if (consumo >= atual) return 0f;
            return Mathf.Clamp((float)(atual - consumo), 0f, maximo);
        }

        /// <summary>
        /// Ajusta o multiplicador de sede vindo do SistemaCalor: fora de zona quente (<= 1) permanece 1.
        /// Em zonas quentes, escala apenas a parcela extra de sede pelo multiplicador de calor.
        /// </summary>
        public static float AjustarMultiplicadorSedeCalor(float multiplicadorSedeCalorBase, float multiplicadorCalor)
        {
            if (float.IsNaN(multiplicadorSedeCalorBase) || float.IsInfinity(multiplicadorSedeCalorBase) || multiplicadorSedeCalorBase <= 1f)
                return 1f;
            float multCalor = SanitizarMultiplicador(multiplicadorCalor);
            double resultado = 1d + ((double)multiplicadorSedeCalorBase - 1d) * multCalor;
            return resultado >= float.MaxValue ? float.MaxValue : (float)resultado;
        }

        /// <summary>Calcula um dano instantâneo aplicando dificuldade (e EscalaCoop opcional) uma única vez.</summary>
        public static float CalcularDano(float danoBase, float multiplicadorDificuldadeDano, EscalaCoop escalaCoop = null, int quantidadeJogadores = 1) =>
            AplicarEscalaCombinada(danoBase, multiplicadorDificuldadeDano, escalaCoop, quantidadeJogadores);

        /// <summary>
        /// Calcula dano contínuo por quadro (ex.: fome/sede zeradas ou calor) com o mesmo total em 30 e 60 fps.
        /// Para dano de calor, passe <paramref name="multiplicadorCalor"/> em <paramref name="multiplicadorExtra"/>
        /// e entregue o resultado direto a Partida.DanoNoJogador (sem aplicar dificuldade outra vez).
        /// </summary>
        public static float CalcularDanoContinuo(
            float danoPorSegundoBase,
            float multiplicadorDificuldadeDano,
            float dt,
            float multiplicadorExtra = 1f)
        {
            float dtSeguro = SanitizarDt(dt);
            if (dtSeguro <= 0f || float.IsNaN(danoPorSegundoBase) || float.IsInfinity(danoPorSegundoBase) || danoPorSegundoBase <= 0f)
                return 0f;

            float multDano = SanitizarMultiplicador(multiplicadorDificuldadeDano);
            float multExtra = SanitizarMultiplicador(multiplicadorExtra);
            double dano = (double)danoPorSegundoBase * multDano * multExtra * dtSeguro;
            if (double.IsNaN(dano) || dano <= 0d) return 0f;
            return dano >= float.MaxValue ? float.MaxValue : (float)dano;
        }

        /// <summary>Ajusta um intervalo entre encontros conforme a frequência da dificuldade.</summary>
        public static double AjustarIntervaloEncontro(double intervaloBaseSegundos, float frequenciaEncontros)
        {
            if (double.IsNaN(intervaloBaseSegundos) || double.IsInfinity(intervaloBaseSegundos) || intervaloBaseSegundos <= 0d)
                return 0d;
            float freq = SanitizarMultiplicador(frequenciaEncontros);
            double ajustado = intervaloBaseSegundos / freq;
            return double.IsNaN(ajustado) || double.IsInfinity(ajustado) || ajustado <= 0d ? 0d : ajustado;
        }

        /// <summary>
        /// Aplica perda parcial na lista de espaços da mochila ao desmaiar (sem alocar memória).
        /// Use <paramref name="indiceInicialMochila"/> = 8 (Inventario.EspacosBarra) para poupar a barra rápida.
        /// Nunca mexe em bolsa-chave ou sobras; retorna o total de unidades removidas.
        /// </summary>
        public static int AplicarPerdaMochilaAoDesmaiar(
            List<EspacoItem> espacos,
            int indiceInicialMochila,
            float fracaoPerda,
            uint semente)
        {
            float fracao = SanitizarFracaoPerda(fracaoPerda);
            if (fracao <= 0f || espacos == null || espacos.Count == 0) return 0;

            int inicio = indiceInicialMochila < 0 ? 0 : indiceInicialMochila;
            if (inicio >= espacos.Count) return 0;

            uint estadoRng = semente == 0u ? 0x9E3779B9u : semente;
            int totalRemovido = 0;

            for (int i = inicio; i < espacos.Count; i++)
            {
                EspacoItem espaco = espacos[i];
                if (espaco.Vazio) continue;

                int quantidade = espaco.quantidade;
                int perder;
                if (quantidade == 1)
                {
                    perder = Sortear01(ref estadoRng) < fracao ? 1 : 0;
                }
                else
                {
                    double exato = (double)quantidade * fracao;
                    int inteiro = (int)exato;
                    double resto = exato - inteiro;
                    perder = inteiro + (Sortear01(ref estadoRng) < resto ? 1 : 0);
                    if (perder > quantidade) perder = quantidade;
                }

                if (perder <= 0) continue;

                totalRemovido += perder;
                int restante = quantidade - perder;
                if (restante <= 0)
                {
                    espacos[i] = default;
                }
                else
                {
                    espaco.quantidade = restante;
                    espacos[i] = espaco;
                }
            }

            return totalRemovido;
        }

        private static float EscalarNaoNegativo(float valorBase, float multiplicador)
        {
            if (float.IsNaN(valorBase) || float.IsInfinity(valorBase) || valorBase <= 0f) return 0f;
            float mult = SanitizarMultiplicador(multiplicador);
            double resultado = (double)valorBase * mult;
            return resultado >= float.MaxValue ? float.MaxValue : (float)resultado;
        }

        private static float Sortear01(ref uint semente)
        {
            semente ^= semente << 13;
            semente ^= semente >> 17;
            semente ^= semente << 5;
            return (semente & 0xFFFFFFu) / 16777216f;
        }
    }
}
