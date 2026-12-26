import type { UserRoleType } from '@/constants/roles';

export interface TenantContext {
  tenantId: string;
  restaurantId: string;
  slug: string;
}

export interface AuthenticatedUser {
  id: string;
  tenantId?: string | null;
  email: string;
  firstName: string;
  lastName: string;
  role: UserRoleType;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  user: AuthenticatedUser;
}

export interface BranchDto {
  id: string;
  name: string;
  address: string;
  city: string;
  phone?: string | null;
  timeZone: string;
  isActive: boolean;
}

export interface RestaurantSummary {
  id: string;
  tenantId: string;
  name: string;
  slug: string;
  description?: string | null;
  cuisineType?: string | null;
  logoUrl?: string | null;
  googleReviewUrl?: string | null;
  welcomeDealTitle: string;
  welcomeDealValidDays: number;
  birthdayLeadDays: number;
  rewardReminderDaysBeforeExpiry: number;
  branches: BranchDto[];
  defaultCountryCode?: string;
}

export type AllergenType =
  | 'Gluten'
  | 'Dairy'
  | 'Eggs'
  | 'Peanuts'
  | 'TreeNuts'
  | 'Soy'
  | 'Fish'
  | 'Shellfish'
  | 'Sesame';

export type AllergenSeverityType = 'Contains' | 'MayContain';

export type ConsentType = 'MarketingSms' | 'MarketingEmail' | 'TransactionalMessages';

export type RewardStatusType = 'Active' | 'Redeemed' | 'Expired' | 'Cancelled';

export type RewardType = 'WelcomeOffer';

export type CustomerSourceType = 'Qr' | 'Manual' | 'Referral';

export interface TableDto {
  id: string;
  restaurantId: string;
  restaurantBranchId: string;
  branchName: string;
  label: string;
  qrToken: string;
  scanUrl: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface MenuCategoryDto {
  id: string;
  name: string;
  description?: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface MenuIngredientDto {
  id: string;
  name: string;
  isOptional: boolean;
  sortOrder: number;
}

export interface MenuAllergenDto {
  id: string;
  allergen: AllergenType;
  severity: AllergenSeverityType;
  notes?: string | null;
}

export interface MenuAvailabilityDto {
  id: string;
  restaurantBranchId?: string | null;
  dayOfWeek: string;
  startTime: string;
  endTime: string;
  isAvailable: boolean;
}

export interface MenuItemDto {
  id: string;
  menuCategoryId: string;
  categoryName: string;
  name: string;
  description?: string | null;
  price: number;
  currency: string;
  imageUrl?: string | null;
  isAvailable: boolean;
  sortOrder: number;
  ingredients: MenuIngredientDto[];
  allergens: MenuAllergenDto[];
  availabilities: MenuAvailabilityDto[];
  allergenInfoVerified?: boolean;
  allergenVerifiedAtUtc?: string | null;
}

export interface PublicMenuIngredientDto {
  name: string;
  isOptional: boolean;
}

export interface PublicMenuAllergenDto {
  allergen: AllergenType;
  severity: AllergenSeverityType;
  notes?: string | null;
}

export interface PublicMenuItemDto {
  id: string;
  name: string;
  description?: string | null;
  price: number;
  currency: string;
  imageUrl?: string | null;
  ingredients: PublicMenuIngredientDto[];
  allergens: PublicMenuAllergenDto[];
  allergenInfoVerified?: boolean;
}

export interface PublicMenuCategoryDto {
  id: string;
  name: string;
  description?: string | null;
  sortOrder: number;
  items: PublicMenuItemDto[];
}

export interface PublicMenuDto {
  restaurantName: string;
  currency: string;
  allergenDisclaimer: string;
  categories: PublicMenuCategoryDto[];
}

export interface PublicScanInfoDto {
  restaurantName: string;
  restaurantSlug: string;
  description?: string | null;
  cuisineType?: string | null;
  logoUrl?: string | null;
  welcomeDealTitle: string;
  welcomeDealValidDays: number;
  tableLabel: string;
  consentTextVersion: string;
  requirePhoneVerification?: boolean;
  marketingSmsConsentText: string;
  marketingEmailConsentText: string;
  privacyNoticeText: string;
  aiAssistantEnabled?: boolean;
  aiGreeting?: string | null;
}

export interface PublicSignupRequest {
  verificationCode?: string;
  name: string;
  phone: string;
  email: string;
  birthday: string;
  marketingSmsOptIn: boolean;
  marketingEmailOptIn: boolean;
}

export interface PublicSignupResponse {
  pairCode?: string;
  signupPoints?: number;
  rewardIssued: boolean;
  alreadyClaimed: boolean;
  message: string;
  rewardCode: string;
  rewardTitle: string;
  issuedAtUtc: string;
  expiresAtUtc: string;
  status: RewardStatusType;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface CustomerListItemDto {
  id: string;
  name: string;
  phone: string;
  email?: string | null;
  birthday?: string | null;
  source: CustomerSourceType;
  firstSeenAtUtc: string;
  lastSeenAtUtc: string;
  visitCount: number;
  hasMarketingSmsConsent: boolean;
  hasMarketingEmailConsent: boolean;
}

export interface CustomerConsentDto {
  id: string;
  consentType: ConsentType;
  granted: boolean;
  consentedAtUtc: string;
  consentTextVersion: string;
  consentTextShown: string;
  source: string;
}

export interface CustomerVisitDto {
  id: string;
  restaurantBranchId: string;
  branchName: string;
  restaurantTableId?: string | null;
  tableLabel?: string | null;
  visitedAtUtc: string;
}

export interface CustomerRewardDto {
  id: string;
  rewardType: RewardType;
  title: string;
  code: string;
  issuedAtUtc: string;
  expiresAtUtc: string;
  status: RewardStatusType;
  redeemedAtUtc?: string | null;
}

export interface CustomerDetailDto {
  id: string;
  name: string;
  phone: string;
  email?: string | null;
  birthday?: string | null;
  source: CustomerSourceType;
  firstSeenAtUtc: string;
  lastSeenAtUtc: string;
  consents: CustomerConsentDto[];
  visits: CustomerVisitDto[];
  rewards: CustomerRewardDto[];
}

export interface PublicChatDishDto {
  id: string;
  name: string;
  description?: string | null;
  price: number;
  currency: string;
  imageUrl?: string | null;
  allergenInfoVerified: boolean;
  ingredients: PublicMenuIngredientDto[];
  allergens: PublicMenuAllergenDto[];
}

export interface PublicChatRequest {
  conversationId?: string | null;
  message: string;
}

export interface PublicChatResponse {
  conversationId: string;
  reply: string;
  dishes: PublicChatDishDto[];
  disclaimer: string;
  needsServerConfirmation: boolean;
  fallbackToMenu: boolean;
}

export interface PublicChatHistoryMessageDto {
  id: string;
  role: 'User' | 'Assistant' | 'System';
  content: string;
  dishes: PublicChatDishDto[];
  needsServerConfirmation: boolean;
  createdAtUtc: string;
}

export interface PublicChatHistoryResponse {
  conversationId: string;
  aiAssistantEnabled: boolean;
  greeting?: string | null;
  disclaimer: string;
  messages: PublicChatHistoryMessageDto[];
}

export interface AiSettingsDto {
  aiAssistantEnabled: boolean;
  aiGreeting?: string | null;
  dailyAiMessageLimit: number;
}

export interface UpdateAiSettingsPayload {
  aiAssistantEnabled: boolean;
  aiGreeting?: string | null;
  dailyAiMessageLimit?: number | null;
}

export interface RestaurantKnowledgeDto {
  id: string;
  title: string;
  content: string;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface UpsertRestaurantKnowledgePayload {
  title: string;
  content: string;
  isActive: boolean;
}

export interface AiUsageSummaryDto {
  totalRequests: number;
  successfulRequests: number;
  failedRequests: number;
  totalInputTokens: number;
  totalOutputTokens: number;
  averageLatencyMs: number;
  requestsTodayUtc: number;
  dailyLimit: number;
}
