# Method (as used in Experiment 40)

## 1. Random sparse network of mixed neuron types (`VnnBpNet.RandomPartiallyConnected`)

* Two linear inputs (x, y ∈ [0,1]), L hidden rows, one sigmoid output.
* Every forward pair (source in an earlier row than destination) is a candidate connection, so connections can skip rows and inputs can reach the output directly.
* A fraction p of the candidates is chosen in a seeded random order (`PartialSeed`). Neurons left without an input or an output are repaired by adding candidates in the same order.
* Weights are drawn uniformly from [−1, 1] (`WeightSeed`).
* **Mixed types** (`MixedTypes`, pool `y=x:20,exp+:20,exp+-:20,sqrt:20,sq:20`): exact equal shares (largest remainder), shuffled over the hidden neurons with the same seeded generator.

| Code | Name | Output, with z = b + Σ w·u |
|---|---|---|
| 1 | `y=x` linear | z |
| 2 | `exp+` sigmoid | σ(z) |
| 3 | `exp+-` centred sigmoid | σ(z) − ½ |
| 4 | `sqrt` quadratic sigmoid | σ(b + Σ w (u − ½)²) |
| 7 | `sq` square-linear | b + Σ w u² |

One quadratic sigmoid fed by x and y gives the boundary w_x (x−½)² + w_y (y−½)² = const, an axis-aligned ellipse whose axis ratio is w_y / w_x (the "textbook form", 3 connections).

## 2. Structural rules (`CleanupTopologyAfterPruning`, `TryContractNeuronAt`)

* **Rule 1:** a hidden neuron with one input is replaced by direct connections to its destinations. Exact for linear neurons (weights multiply, bias carried); for nonlinear neurons it is only a *candidate* for the gated search.
* **Rule 2:** parallel connections are merged; neurons with no input or no output are deleted.
* A one-input `sq` neuron is never merged by the clean-up (u² is not a relay); the gated search may try it.
* The exact part is applied to each new network **before** training.

## 3. Gated pruning search (`PruneGate.cs`, `AutoPruner`)

Every change is a transaction: snapshot, change, retrain (10 000 sample updates; up to two more rounds if close), keep or restore exactly.

* **Reference and noise:** three do-nothing retrains with different seeds. The best gives per-sample reference losses r_i; the spread of their means is the noise ν.
* **Acceptance:** mean paired difference d̄ = mean(c_i − r_i) ≤ τ, with τ = min(ν + 2·se(d), 0.1·mean(r)). Non-finite losses are rejected.
* **Refusal:** if the reference loss is above max(0.02, 2 × trained validation loss), the network is refused and left unchanged.
* **Search order:**
  * A. magnitude batches (75 % first; halve on rejection, grow on acceptance);
  * B. whole hidden neurons, least important first (Σ|outgoing w| × output spread);
  * B2. simpler type (`sq` → `y=x`, `sqrt` → `exp+`), accepted under the same test;
  * C. merges of one-input nonlinear neurons;
  * D. single connections, smallest first;
  * E. random subsets.
* **Rounds:** the search (≤ 100 attempts) is repeated with a freshly measured reference until a round accepts nothing (*converged*). It also stops if the loss rises above 3 × the first reference (*drift stop*), or after 10 rounds.

## 4. Reading the result (`Exp40Runner.FitBoundaryConic`)

The output is evaluated on a 101 × 101 grid; its 0.5-crossings are interpolated, and A x² + B xy + C y² + D x + E y = 1 is fitted by least squares. From the fit we read the centre, the ratio C/A, the normalised cross term |B|/√|AC| and the grid agreement with the true labels.
