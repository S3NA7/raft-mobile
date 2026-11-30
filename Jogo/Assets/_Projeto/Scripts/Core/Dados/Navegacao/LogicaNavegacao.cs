using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Marchas do motor da jangada (V2-02).</summary>
    public enum MarchaNavegacao
    {
        Parado = 0,
        Lento = 1,
        Rapido = 2,
    }

    /// <summary>
    /// Parâmetros puros da navegação, entregues por <c>ConfiguracaoNavegacao</c>.
    /// Mantém <see cref="LogicaNavegacao"/> independente do assembly <c>Jogo</c>.
    /// </summary>
    [Serializable]
    public struct RegrasNavegacao
    {
        public float velocidadeMotor;
        public float fatorMarchaLento;
        public float fatorMarchaRapido;
        public float velocidadeVela;
        public float limiteVelocidadeVela;
        public float aproveitamentoMinimoVela;
        public float velocidadeDeriva;
        public float capacidadeTanque;
        public float combustivelPorOleo;
        public float consumoCombustivelPorSegundo;
        public float fatorConsumoLento;
        public float velocidadeGiroGrausPorSegundo;
        public float suavizacaoAceleracao;
        public float suavizacaoDesaceleracao;
        public float suavizacaoAncora;
        public float distanciaIlhaMinima;
        public float distanciaIlhaMaxima;
        public float anguloMaximoIlhaAFrente;
        public float distanciaReposicionarIlha;
        public float tempoAfastamentoParaReposicionar;
    }

    /// <summary>Entradas do quadro para o passo de navegação (struct sem alocação).</summary>
    public struct EntradaNavegacao
    {
        /// <summary>Entrada contínua do leme em [-1, +1] (usada quando <see cref="temRumoAlvo"/> é falso).</summary>
        public float comandoLeme;
        /// <summary>Quando verdadeiro, o leme gira pelo caminho mais curto até <see cref="rumoAlvo"/>.</summary>
        public bool temRumoAlvo;
        public float rumoAlvo;
        public MarchaNavegacao marcha;
        public bool temMotor;
        public bool ancorada;
        public bool velaAtiva;
        public float anguloVela;
        public float ventoX;
        public float ventoZ;
        public float forcaVento;
        public float derivaX;
        public float derivaZ;
    }

    /// <summary>
    /// Lógica pura da navegação da jangada (V2-02):
    /// - A jangada não gira; apenas o <see cref="Rumo"/> varia aos poucos (graus/s).
    /// - Velocidade horizontal suavizada por integração analítica (independente de 30/60 fps).
    /// - Vela depende da direção e força do vento; motor dá velocidade constante por marcha
    ///   e consome combustível por segundo; sem combustível, desacelera sem tranco.
    /// - Âncora desacelera até parar e impede propulsão/consumo.
    /// - Zero alocação por quadro; sem MonoBehaviour nem física.
    /// </summary>
    public sealed class LogicaNavegacao
    {
        private const float DtSanidadeMaximo = 3600f;
        private const float LimiarZero = 1e-6f;

        private RegrasNavegacao regras;

        public double PosicaoX { get; private set; }
        public double PosicaoZ { get; private set; }
        public float Rumo { get; private set; }
        public float VelocidadeX { get; private set; }
        public float VelocidadeZ { get; private set; }
        public float VelocidadeEscalar => Mathf.Sqrt(VelocidadeX * VelocidadeX + VelocidadeZ * VelocidadeZ);
        public float Combustivel { get; private set; }
        public float FracaoCombustivel => regras.capacidadeTanque > 0f ? Mathf.Clamp01(Combustivel / regras.capacidadeTanque) : 0f;
        public bool MotorAtivoNoUltimoPasso { get; private set; }
        public MarchaNavegacao MarchaAtual { get; private set; }
        public bool Ancorada { get; private set; }
        public RegrasNavegacao Regras => regras;

        public LogicaNavegacao(
            in RegrasNavegacao regras,
            double posicaoX = 0d,
            double posicaoZ = 0d,
            float rumo = 0f,
            float combustivel = 0f)
        {
            this.regras = SanitizarRegras(in regras);
            DefinirEstado(posicaoX, posicaoZ, rumo, 0f, 0f, combustivel);
        }

        public void AtualizarRegras(in RegrasNavegacao novasRegras)
        {
            regras = SanitizarRegras(in novasRegras);
            Combustivel = Mathf.Clamp(Combustivel, 0f, regras.capacidadeTanque);
        }

        public void DefinirEstado(
            double posicaoX,
            double posicaoZ,
            float rumo,
            float velocidadeX = 0f,
            float velocidadeZ = 0f,
            float combustivel = 0f)
        {
            PosicaoX = FinitoOuZero(posicaoX);
            PosicaoZ = FinitoOuZero(posicaoZ);
            Rumo = NormalizarAngulo(rumo);
            VelocidadeX = FinitoOuZero(velocidadeX);
            VelocidadeZ = FinitoOuZero(velocidadeZ);
            Combustivel = Mathf.Clamp(FinitoOuZero(combustivel), 0f, regras.capacidadeTanque);
            MotorAtivoNoUltimoPasso = false;
        }

        /// <summary>
        /// Ajusta a posição ao recentrar a <c>OrigemFlutuante</c>, preservando velocidade e rumo.
        /// </summary>
        public void Recentrar(double deslocamentoX, double deslocamentoZ)
        {
            PosicaoX += FinitoOuZero(deslocamentoX);
            PosicaoZ += FinitoOuZero(deslocamentoZ);
        }

        /// <summary>Sobrecarga de conveniência para <c>OrigemFlutuante.Recentrou</c>.</summary>
        public void Recentrar(Vector3 deslocamento)
        {
            Recentrar(deslocamento.x, deslocamento.z);
        }

        /// <summary>Adiciona combustível direto ao tanque e devolve quanto entrou.</summary>
        public float AbastecerCombustivel(float quantidade)
        {
            if (float.IsNaN(quantidade) || float.IsInfinity(quantidade) || quantidade <= 0f) return 0f;
            float antes = Combustivel;
            Combustivel = Mathf.Clamp(Combustivel + quantidade, 0f, regras.capacidadeTanque);
            return Combustivel - antes;
        }

        /// <summary>Consome unidades de óleo da refinaria até encher o tanque; devolve quantas foram usadas.</summary>
        public int AbastecerOleo(int unidades)
        {
            if (unidades <= 0 || regras.combustivelPorOleo <= 0f || regras.capacidadeTanque <= 0f) return 0;
            int usadas = 0;
            while (usadas < unidades && Combustivel < regras.capacidadeTanque - LimiarZero)
            {
                Combustivel = Mathf.Min(regras.capacidadeTanque, Combustivel + regras.combustivelPorOleo);
                usadas++;
            }
            return usadas;
        }

        /// <summary>Avança um passo da simulação sem alocar memória.</summary>
        public void Atualizar(float dt, in EntradaNavegacao entrada)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            if (dt > DtSanidadeMaximo) dt = DtSanidadeMaximo;

            Ancorada = entrada.ancorada;
            MarchaAtual = entrada.marcha;

            float rumoAntes = Rumo;
            float passoRumo = regras.velocidadeGiroGrausPorSegundo * dt;
            if (entrada.temRumoAlvo && EhFinito(entrada.rumoAlvo))
            {
                Rumo = AvancarAngulo(rumoAntes, entrada.rumoAlvo, passoRumo);
            }
            else if (EhFinito(entrada.comandoLeme) && entrada.comandoLeme != 0f)
            {
                float comando = Mathf.Clamp(entrada.comandoLeme, -1f, 1f);
                Rumo = NormalizarAngulo(rumoAntes + comando * passoRumo);
            }

            CalcularVelocidadeBase(in entrada, out float baseAlvoX, out float baseAlvoZ);

            float fatorMarcha = FatorMarcha(entrada.marcha);
            float fatorConsumo = FatorConsumo(entrada.marcha);
            bool querMotor = !entrada.ancorada && entrada.temMotor && fatorMarcha > 0f && regras.velocidadeMotor > 0f;
            float taxaConsumo = querMotor ? Mathf.Max(0f, regras.consumoCombustivelPorSegundo * fatorConsumo) : 0f;

            if (!querMotor || Combustivel <= 0f)
            {
                MotorAtivoNoUltimoPasso = false;
                AvancarVelocidadeEPosicao(baseAlvoX, baseAlvoZ, entrada.ancorada, dt);
                return;
            }

            float consumoTotal = taxaConsumo * dt;
            float velocidadeMotor = regras.velocidadeMotor * fatorMarcha;

            if (taxaConsumo <= 0f || Combustivel >= consumoTotal)
            {
                Combustivel = Mathf.Max(0f, Combustivel - consumoTotal);
                float rumoMedio = RumoMedio(rumoAntes, Rumo);
                DirecaoDoRumo(rumoMedio, out float dirX, out float dirZ);
                AvancarVelocidadeEPosicao(dirX * velocidadeMotor, dirZ * velocidadeMotor, false, dt);
                MotorAtivoNoUltimoPasso = true;
                return;
            }

            // O combustível acaba no meio do quadro: integra exatamente o trecho com motor e depois desacelera suave.
            float dtComMotor = Mathf.Clamp(Combustivel / taxaConsumo, 0f, dt);
            float dtSemMotor = dt - dtComMotor;
            float fracao = dt > 0f ? dtComMotor / dt : 0f;
            float deltaRumoTotal = DiferencaAngular(rumoAntes, Rumo);
            float rumoFimMotor = NormalizarAngulo(rumoAntes + deltaRumoTotal * fracao);
            float rumoMedioMotor = RumoMedio(rumoAntes, rumoFimMotor);

            if (dtComMotor > 0f)
            {
                DirecaoDoRumo(rumoMedioMotor, out float dirX, out float dirZ);
                AvancarVelocidadeEPosicao(dirX * velocidadeMotor, dirZ * velocidadeMotor, false, dtComMotor);
            }
            Combustivel = 0f;
            if (dtSemMotor > 0f)
            {
                AvancarVelocidadeEPosicao(baseAlvoX, baseAlvoZ, false, dtSemMotor);
            }
            MotorAtivoNoUltimoPasso = false;
        }

        /// <summary>Calcula a posição da ilha-alvo à frente do rumo atual, entre 250 e 400 m (conforme regras).</summary>
        public void PosicionarIlhaAlvoAFrente(
            float fatorDistancia01,
            float fatorAnguloMenos1A1,
            out double ilhaX,
            out double ilhaZ)
        {
            CalcularPosicaoIlhaAlvo(PosicaoX, PosicaoZ, Rumo, in regras, fatorDistancia01, fatorAnguloMenos1A1, out ilhaX, out ilhaZ);
        }

        // ---------- Regras puras estáticas ----------

        public static void CalcularPosicaoIlhaAlvo(
            double jangadaX,
            double jangadaZ,
            float rumoGraus,
            in RegrasNavegacao regras,
            float fatorDistancia01,
            float fatorAnguloMenos1A1,
            out double ilhaX,
            out double ilhaZ)
        {
            float distMin = EhFinito(regras.distanciaIlhaMinima) ? Mathf.Max(1f, regras.distanciaIlhaMinima) : 250f;
            float distMax = EhFinito(regras.distanciaIlhaMaxima) ? Mathf.Max(distMin, regras.distanciaIlhaMaxima) : Mathf.Max(distMin, 400f);
            float anguloMax = EhFinito(regras.anguloMaximoIlhaAFrente) ? Mathf.Clamp(regras.anguloMaximoIlhaAFrente, 0f, 89f) : 35f;

            float tDist = float.IsNaN(fatorDistancia01) || float.IsInfinity(fatorDistancia01) ? 0.5f : Mathf.Clamp01(fatorDistancia01);
            float tAng = float.IsNaN(fatorAnguloMenos1A1) || float.IsInfinity(fatorAnguloMenos1A1) ? 0f : Mathf.Clamp(fatorAnguloMenos1A1, -1f, 1f);

            float distancia = Mathf.Lerp(distMin, distMax, tDist);
            float angulo = NormalizarAngulo(rumoGraus + tAng * anguloMax);
            LogicaIlhas.PosicaoAFrente(FinitoOuZero(jangadaX), FinitoOuZero(jangadaZ), angulo, distancia, out ilhaX, out ilhaZ);
        }

        /// <summary>
        /// Rede de segurança: decide se a ilha-alvo deve reaparecer no rumo atual após afastamento excessivo.
        /// Nunca reposiciona enquanto o jogador está na ilha ou se ela já foi visitada.
        /// </summary>
        public static bool DeveReposicionarIlhaAlvo(
            double jangadaX,
            double jangadaZ,
            double ilhaX,
            double ilhaZ,
            float rumoGraus,
            bool jogadorNaIlha,
            bool ilhaVisitada,
            float tempoAfastando,
            float dt,
            in RegrasNavegacao regras,
            out float novoTempoAfastando)
        {
            novoTempoAfastando = 0f;
            if (jogadorNaIlha || ilhaVisitada) return false;

            float dtValido = EhFinito(dt) && dt > 0f ? Mathf.Min(dt, DtSanidadeMaximo) : 0f;
            float tempoAtual = EhFinito(tempoAfastando) && tempoAfastando > 0f ? tempoAfastando : 0f;

            double jx = FinitoOuZero(jangadaX);
            double jz = FinitoOuZero(jangadaZ);
            double ix = FinitoOuZero(ilhaX);
            double iz = FinitoOuZero(ilhaZ);

            double dist = LogicaIlhas.Distancia(jx, jz, ix, iz);
            float distMax = EhFinito(regras.distanciaIlhaMaxima) ? Mathf.Max(1f, regras.distanciaIlhaMaxima) : 400f;
            float distRepos = EhFinito(regras.distanciaReposicionarIlha) ? Mathf.Max(distMax, regras.distanciaReposicionarIlha) : Mathf.Max(distMax, 600f);

            if (dist >= distRepos) return true;

            float tempoLimite = EhFinito(regras.tempoAfastamentoParaReposicionar) ? Mathf.Max(0f, regras.tempoAfastamentoParaReposicionar) : 60f;
            if (tempoLimite <= 0f || dist <= LimiarZero) return false;

            DirecaoDoRumo(rumoGraus, out float dirX, out float dirZ);
            double invDist = 1d / dist;
            double paraIlhaX = (ix - jx) * invDist;
            double paraIlhaZ = (iz - jz) * invDist;
            double dot = paraIlhaX * dirX + paraIlhaZ * dirZ;

            if (dist > distMax && dot < 0d)
            {
                float acumulado = tempoAtual + dtValido;
                if (acumulado >= tempoLimite) return true;
                novoTempoAfastando = acumulado;
                return false;
            }

            novoTempoAfastando = Mathf.Max(0f, tempoAtual - dtValido);
            return false;
        }

        /// <summary>Reposiciona a ilha-alvo diretamente no rumo atual, entre a distância mínima e máxima.</summary>
        public static void ReposicionarIlhaNoRumoAtual(
            double jangadaX,
            double jangadaZ,
            float rumoGraus,
            in RegrasNavegacao regras,
            float fatorDistancia01,
            out double ilhaX,
            out double ilhaZ)
        {
            CalcularPosicaoIlhaAlvo(jangadaX, jangadaZ, rumoGraus, in regras, fatorDistancia01, 0f, out ilhaX, out ilhaZ);
        }

        public static float NormalizarAngulo(float graus)
        {
            if (!EhFinito(graus)) return 0f;
            float r = graus % 360f;
            if (r < 0f) r += 360f;
            if (r >= 360f) r = 0f;
            return r;
        }

        /// <summary>Menor diferença angular assinada de <paramref name="deGraus"/> até <paramref name="paraGraus"/> em (-180, 180].</summary>
        public static float DiferencaAngular(float deGraus, float paraGraus)
        {
            float a = NormalizarAngulo(deGraus);
            float b = NormalizarAngulo(paraGraus);
            float diff = b - a;
            if (diff > 180f) diff -= 360f;
            else if (diff <= -180f) diff += 360f;
            return diff;
        }

        /// <summary>Gira pelo caminho mais curto sem ultrapassar <paramref name="passoMaximoGraus"/>.</summary>
        public static float AvancarAngulo(float atualGraus, float alvoGraus, float passoMaximoGraus)
        {
            float atual = NormalizarAngulo(atualGraus);
            if (!EhFinito(passoMaximoGraus) || passoMaximoGraus <= 0f) return atual;
            float delta = DiferencaAngular(atual, alvoGraus);
            if (Mathf.Abs(delta) <= passoMaximoGraus) return NormalizarAngulo(alvoGraus);
            return NormalizarAngulo(atual + Mathf.Sign(delta) * passoMaximoGraus);
        }

        /// <summary>Convenção do projeto: 0° = +Z, 90° = +X.</summary>
        public static void DirecaoDoRumo(float rumoGraus, out float dirX, out float dirZ)
        {
            float rad = NormalizarAngulo(rumoGraus) * Mathf.Deg2Rad;
            dirX = Mathf.Sin(rad);
            dirZ = Mathf.Cos(rad);
        }

        /// <summary>Aproveitamento da vela conforme o alinhamento com o vento (contra = mínimo, a favor = 1).</summary>
        public static float AproveitamentoVento(float anguloVelaGraus, float ventoX, float ventoZ, float aproveitamentoMinimo)
        {
            if (!EhFinito(ventoX) || !EhFinito(ventoZ)) return 0f;
            float mag2 = ventoX * ventoX + ventoZ * ventoZ;
            if (mag2 <= LimiarZero * LimiarZero) return 0f;

            float invMag = 1f / Mathf.Sqrt(mag2);
            DirecaoDoRumo(anguloVelaGraus, out float velaX, out float velaZ);
            float dot = velaX * (ventoX * invMag) + velaZ * (ventoZ * invMag);
            float min = EhFinito(aproveitamentoMinimo) ? Mathf.Clamp01(aproveitamentoMinimo) : 0f;
            return Mathf.Clamp(Mathf.Max(min, dot), 0f, 1f);
        }

        // ---------- Internos ----------

        private float FatorMarcha(MarchaNavegacao marcha)
        {
            switch (marcha)
            {
                case MarchaNavegacao.Lento: return regras.fatorMarchaLento;
                case MarchaNavegacao.Rapido: return regras.fatorMarchaRapido;
                default: return 0f;
            }
        }

        private float FatorConsumo(MarchaNavegacao marcha)
        {
            switch (marcha)
            {
                case MarchaNavegacao.Lento: return regras.fatorConsumoLento;
                case MarchaNavegacao.Rapido: return 1f;
                default: return 0f;
            }
        }

        private void CalcularVelocidadeBase(in EntradaNavegacao entrada, out float alvoX, out float alvoZ)
        {
            alvoX = 0f;
            alvoZ = 0f;
            if (entrada.ancorada) return;

            if (regras.velocidadeDeriva > 0f && EhFinito(entrada.derivaX) && EhFinito(entrada.derivaZ))
            {
                float d2 = entrada.derivaX * entrada.derivaX + entrada.derivaZ * entrada.derivaZ;
                if (d2 > LimiarZero * LimiarZero)
                {
                    float inv = regras.velocidadeDeriva / Mathf.Sqrt(d2);
                    alvoX += entrada.derivaX * inv;
                    alvoZ += entrada.derivaZ * inv;
                }
            }

            if (entrada.velaAtiva && regras.velocidadeVela > 0f && EhFinito(entrada.forcaVento) && entrada.forcaVento > 0f)
            {
                float aprov = AproveitamentoVento(entrada.anguloVela, entrada.ventoX, entrada.ventoZ, regras.aproveitamentoMinimoVela);
                float impulsoVela = regras.velocidadeVela * aprov * entrada.forcaVento;
                if (regras.limiteVelocidadeVela > 0f && impulsoVela > regras.limiteVelocidadeVela)
                {
                    impulsoVela = regras.limiteVelocidadeVela;
                }
                DirecaoDoRumo(entrada.anguloVela, out float vx, out float vz);
                alvoX += vx * impulsoVela;
                alvoZ += vz * impulsoVela;
            }
        }

        private void AvancarVelocidadeEPosicao(float alvoX, float alvoZ, bool ancorada, float dt)
        {
            float taxa;
            if (ancorada)
            {
                taxa = regras.suavizacaoAncora;
            }
            else
            {
                float atual2 = VelocidadeX * VelocidadeX + VelocidadeZ * VelocidadeZ;
                float alvo2 = alvoX * alvoX + alvoZ * alvoZ;
                taxa = alvo2 > atual2 ? regras.suavizacaoAceleracao : regras.suavizacaoDesaceleracao;
            }

            IntegrarEixo(PosicaoX, VelocidadeX, alvoX, taxa, dt, out double novaPosX, out float novaVelX);
            IntegrarEixo(PosicaoZ, VelocidadeZ, alvoZ, taxa, dt, out double novaPosZ, out float novaVelZ);

            PosicaoX = novaPosX;
            PosicaoZ = novaPosZ;
            VelocidadeX = novaVelX;
            VelocidadeZ = novaVelZ;
        }

        private static void IntegrarEixo(
            double pos,
            float vel,
            float velAlvo,
            float taxa,
            float dt,
            out double novaPos,
            out float novaVel)
        {
            if (taxa <= 1e-5f)
            {
                novaVel = vel;
                novaPos = pos + (double)vel * dt;
                return;
            }
            double exp = Math.Exp(-(double)taxa * dt);
            double fator = 1d - exp;
            double dv = (double)vel - velAlvo;
            novaVel = (float)(velAlvo + dv * exp);
            novaPos = pos + (double)velAlvo * dt + dv * fator / taxa;
        }

        private static float RumoMedio(float deGraus, float paraGraus)
        {
            return NormalizarAngulo(deGraus + 0.5f * DiferencaAngular(deGraus, paraGraus));
        }

        private static RegrasNavegacao SanitizarRegras(in RegrasNavegacao r)
        {
            float distMin = NaoNegativo(r.distanciaIlhaMinima, 250f);
            float distMax = Mathf.Max(distMin, NaoNegativo(r.distanciaIlhaMaxima, 400f));
            return new RegrasNavegacao
            {
                velocidadeMotor = NaoNegativo(r.velocidadeMotor, 0f),
                fatorMarchaLento = Mathf.Clamp01(FinitoOuZero(r.fatorMarchaLento)),
                fatorMarchaRapido = Mathf.Max(0f, FinitoOuZero(r.fatorMarchaRapido)),
                velocidadeVela = NaoNegativo(r.velocidadeVela, 0f),
                limiteVelocidadeVela = NaoNegativo(r.limiteVelocidadeVela, 0f),
                aproveitamentoMinimoVela = Mathf.Clamp01(FinitoOuZero(r.aproveitamentoMinimoVela)),
                velocidadeDeriva = NaoNegativo(r.velocidadeDeriva, 0f),
                capacidadeTanque = NaoNegativo(r.capacidadeTanque, 0f),
                combustivelPorOleo = NaoNegativo(r.combustivelPorOleo, 0f),
                consumoCombustivelPorSegundo = NaoNegativo(r.consumoCombustivelPorSegundo, 0f),
                fatorConsumoLento = Mathf.Clamp01(FinitoOuZero(r.fatorConsumoLento)),
                velocidadeGiroGrausPorSegundo = NaoNegativo(r.velocidadeGiroGrausPorSegundo, 0f),
                suavizacaoAceleracao = NaoNegativo(r.suavizacaoAceleracao, 0f),
                suavizacaoDesaceleracao = NaoNegativo(r.suavizacaoDesaceleracao, 0f),
                suavizacaoAncora = NaoNegativo(r.suavizacaoAncora, 0f),
                distanciaIlhaMinima = distMin,
                distanciaIlhaMaxima = distMax,
                anguloMaximoIlhaAFrente = Mathf.Clamp(NaoNegativo(r.anguloMaximoIlhaAFrente, 0f), 0f, 89f),
                distanciaReposicionarIlha = Mathf.Max(distMax, NaoNegativo(r.distanciaReposicionarIlha, distMax)),
                tempoAfastamentoParaReposicionar = NaoNegativo(r.tempoAfastamentoParaReposicionar, 0f),
            };
        }

        private static bool EhFinito(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static float FinitoOuZero(float v) => EhFinito(v) ? v : 0f;
        private static double FinitoOuZero(double v) => !double.IsNaN(v) && !double.IsInfinity(v) ? v : 0d;
        private static float NaoNegativo(float v, float reserva) => EhFinito(v) ? Mathf.Max(0f, v) : reserva;
    }
}
