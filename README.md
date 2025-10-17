# MeteoVin — ETL IPMA → KNIME → MySQL → Power BI

**Objetivo:** identificar **dias favoráveis por casta** (vinho) para Braga, a partir da previsão diária do IPMA.  
**Stack:** C# (.NET) para obter dados → KNIME para transformar → MySQL para armazenar → Power BI para visualizar.

---

## 1) Arquitetura (visão geral)

```
IPMA API → (.NET Worker) → CSV/JSON
                    │
                    └──→ KNIME (parse, limpeza, cálculos: TempMedia, Amp=Tmax−Tmin, GDD, Scores)
                              │
                              └──→ MySQL (tabela daily_evaluation)
                                         │
                                         └──→ Power BI (dashboard 1 página)
```

**Conceitos:**
- **Amp** (amplitude térmica) = `TMax − TMin`  
- **GDD** (Growing Degree Days) = `max(((TMax + TMin)/2) − 10, 0)`  
- **Score do dia** = combinação de regras (temperatura média, amplitude, precipitação).  
- **status** = “FAVORÁVEL” quando o `score_dia` ≥ limiar definido.

---

## 2) Estrutura do repositório

```
meteo-vin/
├─ README.md
├─ .gitignore
├─ src-dotnet/
│  └─ MeteoVin.Worker/
│     ├─ WeatherWorkerApi.csproj
│     ├─ Program.cs
│     ├─ IpmaFetcherService.cs
│     ├─ Properties/launchSettings.json
│     ├─ appsettings.json          
│
├─ knime/
│  └─ workflow.knwf                # workflow exportado do KNIME
├─ sql/
│  ├
│  ├─ 010_schema.sql               # CREATE TABLE daily_evaluation
│  
├─ powerbi/
│  └─ dashboard.pbix               # relatório Power BI (1 página)
└─ docs/
   ├─ relatorio.pdf                # relatório pdf
```

---

## 3) Pré-requisitos

- **.NET 8 SDK**
- **KNIME Analytics Platform 5.7** (ou superior)
- **MySQL Server** + **Workbench**
- **Power BI Desktop**

---

## 4) Como correr (passo a passo)

### 4.1 Base de Dados (MySQL)
1. Criar BD e utilizador (opcional):
2. Criar tabela:
   ```bash
   mysql -u root -p meteovin < sql/010_schema.sql

### 4.2 Worker (.NET)
```bash
cd src-dotnet/MeteoVin.Worker
copy appsettings.json   # editar se necessário (portas/paths)
dotnet run
```
O worker vai obter/servir dados para o KNIME (CSV/JSON conforme configurado).

### 4.3 KNIME (ETL)
1. Abrir **`knime/workflow.knwf`**.  
2. Executar o workflow (GET → JSON Path → transformações → regras → **DB Writer/Merger** para `meteovin.daily_evaluation`).  
   - No final, deves ver linhas novas na tabela.

### 4.4 Power BI
1. Abrir **`powerbi/dashboard.pbix`**.  
2. Clicar **Refresh**.  
3. Usar os slicers de **Data** e **Casta**.  
   - Visuais incluídos: KPIs (Dias favoráveis, Dias no período, GDD total), Ranking por casta, Linha (temp. média), Barras (precipitação), Donut (% favoráveis), Matriz (dias bons por casta), Tabela Top 10.

---

