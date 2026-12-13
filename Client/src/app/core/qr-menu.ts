import QRCode from 'qrcode';

/**
 * Customer QR menu helpers. Every active restaurant has a public menu link and QR
 * code. Online ordering and table booking from it are a SuperAdmin-controlled
 * module (Restaurant.OnlineServicesAllowed); check that flag before offering them.
 */

export interface QrMenuLinkOptions {
  /** Branch code, for restaurants with more than one branch. */
  branch?: string | null;
  /** Table number printed on a table tent so customers do not have to type it. */
  table?: string | null;
}

/** Public, customer-facing URL of a restaurant's QR menu. */
export function qrMenuUrl(slug: string, options: QrMenuLinkOptions = {}): string {
  const origin = typeof window !== 'undefined' ? window.location.origin : '';
  const url = new URL(`/m/${encodeURIComponent(slug)}`, origin || 'http://localhost');
  if (options.branch?.trim()) url.searchParams.set('branch', options.branch.trim());
  if (options.table?.trim()) url.searchParams.set('table', options.table.trim());
  return origin ? url.toString() : `${url.pathname}${url.search}`;
}

/** Renders the QR code for a link as a PNG data URL. */
export function qrCodeDataUrl(text: string, size = 320): Promise<string> {
  return QRCode.toDataURL(text, { width: size, margin: 2, errorCorrectionLevel: 'M' });
}

export type CustomerOrderStatus = 'PENDING' | 'ACCEPTED' | 'REJECTED';

export interface CustomerOrderItem {
  menuItemId: string;
  name: string;
  unitPrice: number;
  quantity: number;
  notes?: string | null;
}

export interface CustomerOrder {
  id: string;
  code: string;
  status: CustomerOrderStatus;
  orderType: 'DINE_IN' | 'TAKEAWAY' | 'TAKEOUT';
  tableNumber?: string | null;
  customerName?: string | null;
  customerPhone?: string | null;
  notes?: string | null;
  estimatedTotal: number;
  rejectionReason?: string | null;
  orderId?: string | null;
  branchId: string;
  createdAt: string;
  handledAt?: string | null;
  items: CustomerOrderItem[];
}

export interface QrMenuItem {
  id: string;
  name: string;
  nameAm?: string | null;
  description?: string | null;
  unitPrice: number;
  isAvailable: boolean;
  imageUrl?: string | null;
  /** 0 not applicable (drinks), 1 fasting, 2 non-fasting. */
  fastingType?: number;
  isFeatured?: boolean;
}

export interface QrMenuCategory {
  id: string;
  name: string;
  description?: string | null;
  /** 1 food, 2 beverage, 3 extra. */
  type?: number;
  items: QrMenuItem[];
}

export interface QrMenuBranch {
  id: string;
  name: string;
  code: string;
  address?: string | null;
  takeawayFee: number;
}

export interface QrMenu {
  restaurantName: string;
  slug: string;
  description?: string | null;
  logoUrl?: string | null;
  coverImageUrl?: string | null;
  /** Online ordering and booking are available; otherwise the menu is view-only. */
  onlineServicesEnabled: boolean;
  branches: QrMenuBranch[];
  categories: QrMenuCategory[];
}

export type TableBookingStatus = 'PENDING' | 'CONFIRMED' | 'DECLINED' | 'CANCELLED';

/** What the customer sees about their own booking request. */
export interface PublicTableBooking {
  id: string;
  code: string;
  status: TableBookingStatus;
  partySize: number;
  reservedFor: string;
  tableNumber?: string | null;
  staffNote?: string | null;
}

/** Staff view of a booking request. */
export interface TableBooking extends PublicTableBooking {
  customerName: string;
  customerPhone: string;
  notes?: string | null;
  branchId: string;
  createdAt: string;
  handledAt?: string | null;
}
