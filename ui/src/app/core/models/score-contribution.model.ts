/**
 * TypeScript models for score contribution breakdown.
 * These match the backend C# models from BullMonitor.Data.Abstractions.
 *
 * Shows per-contributor participation in score calculation, including
 * model-readiness status (loaded, applicable) and proxy implementation flags.
 *
 * Since ML contributors are currently disabled (May 2026, F1 ≈ 0),
 * this mostly reports diagnostic metadata. When re-enabled via BACKLOG.md E-07,
 * actual per-contributor scores will populate.
 */

/** Single model contributor's participation and metadata. */
export interface ContributorDetail {
  /** Unique model name (e.g., "DefensiveOverlay", "ConsensusMomentum"). */
  name: string;

  /** Relative weight of this contributor in weighted scoring (e.g., 0.02 for 2%). */
  weight: number;

  /** True if this model's artifacts (engine, sidecar) loaded successfully. */
  isLoaded: boolean;

  /** True if sufficient data available for this model to score (default true). */
  isApplicable: boolean;

  /** Reason this model was skipped or returned null (e.g., "AUC below threshold"). */
  reason: string | null;

  /** Per-submodel scores for ensemble contributors (e.g., individual analyst models). */
  subModels: SubModelScore[];

  /** Conceptual category for UI grouping (e.g., "Defensive Gate", "Analyst Consensus"). */
  category: string | null;

  /** Emoji to display in badge (e.g., "🛡️" for defensive). */
  iconEmoji: string | null;

  /** True if this is a proxy implementation pending faithful version. */
  isProxyImplementation: boolean;

  /** Backlog item tracking faithful re-implementation (e.g., "E-3X-Idea5-Implementation"). */
  faithfulImplementationBacklogItem: string | null;

  /** Actual raw score contributed by this model (0–100) when active. Null when N/A or skipped. */
  contributedScore: number | null;
}

/** Per-submodel score in ensemble contributors (e.g., individual analyst consensus model). */
export interface SubModelScore {
  /** Name or index of the submodel. */
  name: string;

  /** Raw score (0–100) returned by this submodel. */
  score: number;

  /** Weight applied to this submodel in the ensemble. */
  weight: number;
}

/** Breakdown of how different contributors influenced the overall score. */
export interface ScoreContributionBreakdown {
  /** List of contributor details showing participation, weights, scores. */
  contributors: ContributorDetail[];

  /** Metadata note about proxy implementations or roadmap status. */
  ideasNote: string | null;
}
