import { inject, Injectable } from '@angular/core';
import { CanActivateFn, RedirectFunction, Router } from '@angular/router';
import { ApiService, PagedEnvelope } from './api.service';
import { AuthService } from './auth.service';
import { I18nService, locale, translate } from './i18n';
import { dateFromKey } from './models';
import { IconName } from '../shared/icon';
import type { BranchTarget } from '../shared/branch-picker';

/** Permission strings issued by the API (RestaurantManagement.Infrustructure.Common.Constants.Permissions). */
export const FinancePermissions = {
  view: 'finance.view',
  record: 'finance.record',
  configure: 'finance.configure',
  payroll: 'finance.payroll',
  reports: 'finance.reports',
} as const;

export const FINANCE_PAGE_SIZE = 20;

export type FinanceEntryType = 'EXPENSE' | 'INCOME';
export type FinanceGroup = 'COSTOFGOODS' | 'PAYROLL' | 'OPERATING' | 'TAXANDFINANCE' | 'OTHERINCOME' | 'CASHONLY';
export type FinanceMethod = 'CASH' | 'BANK' | 'TELEBIRR' | 'CBE' | 'OTHER';
export type FinanceStatus = 'PAID' | 'UNPAID' | 'OVERDUE' | 'VOIDED' | 'NOTRECORDED';
export type FinanceFrequency = 'WEEKLY' | 'MONTHLY' | 'QUARTERLY' | 'YEARLY';
export type StockCostMethod = 'PURCHASES' | 'USAGE';

export interface FinanceCategory {
  id: string;
  name: string;
  nameAm: string | null;
  type: FinanceEntryType;
  group: FinanceGroup;
  sortOrder: number;
  isActive: boolean;
}

export type FinanceCategoryInput = Omit<FinanceCategory, 'id'>;

export interface FinanceEntry {
  id: string;
  reference: string;
  type: FinanceEntryType;
  categoryId: string;
  categoryName: string;
  categoryNameAm: string | null;
  categoryGroup: FinanceGroup;
  description: string;
  party: string | null;
  amount: number;
  entryDate: string;
  paidOn: string | null;
  dueDate: string | null;
  paymentMethod: FinanceMethod | null;
  status: FinanceStatus;
  documentNumber: string | null;
  note: string | null;
  employeeId: string | null;
  payPeriod: string | null;
  fromRecurring: boolean;
  recordedBy: string | null;
  voidReason: string | null;
}

export interface FinanceEntryInput {
  categoryId: string;
  description: string | null;
  party: string | null;
  amount: number;
  entryDate: string | null;
  isPaid: boolean;
  paidOn: string | null;
  paymentMethod: FinanceMethod | null;
  dueDate: string | null;
  documentNumber: string | null;
  note: string | null;
}

export interface FinanceEntryFilter {
  type?: FinanceEntryType | '';
  categoryId?: string;
  status?: FinanceStatus | 'ALL' | '';
  from?: string;
  to?: string;
  search?: string;
}

export interface FinanceEntryTotals {
  expenses: number;
  income: number;
  unpaidExpenses: number;
  unpaidIncome: number;
}

export interface RecurringBill {
  id: string;
  name: string;
  categoryId: string;
  categoryName: string;
  categoryNameAm: string | null;
  party: string | null;
  amount: number;
  frequency: FinanceFrequency;
  nextDueDate: string;
  note: string | null;
  isActive: boolean;
  isDue: boolean;
}

export type RecurringBillInput = Pick<
  RecurringBill,
  'name' | 'categoryId' | 'party' | 'amount' | 'frequency' | 'nextDueDate' | 'note' | 'isActive'
>;

export interface FinanceEmployee {
  id: string;
  fullName: string;
  jobTitle: string | null;
  phone: string | null;
  bankAccount: string | null;
  monthlySalary: number;
  hasAccount: boolean;
  isActive: boolean;
}

export type FinanceEmployeeInput = Omit<FinanceEmployee, 'id' | 'hasAccount'>;

export interface PayrollLine {
  employeeId: string;
  fullName: string;
  jobTitle: string | null;
  bankAccount: string | null;
  baseSalary: number;
  bonus: number;
  deduction: number;
  netPay: number;
  entryId: string | null;
  reference: string | null;
  status: FinanceStatus;
  paidOn: string | null;
}

export interface PayrollMonth {
  period: string;
  total: number;
  paid: number;
  remaining: number;
  lines: PayrollLine[];
}

export interface RunPayrollInput {
  period: string;
  isPaid: boolean;
  paidOn: string | null;
  paymentMethod: FinanceMethod | null;
  lines: { employeeId: string; bonus: number; deduction: number; note: string | null }[];
}

export interface FinanceSettings {
  stockCostMethod: StockCostMethod;
  deductSalesTax: boolean;
}

export interface ProfitStatement {
  grossSales: number;
  refunds: number;
  salesTax: number;
  netSales: number;
  stockCost: number;
  otherCostOfGoods: number;
  costOfGoods: number;
  grossProfit: number;
  otherIncome: number;
  payroll: number;
  operating: number;
  operatingProfit: number;
  taxAndFinance: number;
  netProfit: number;
  totalIncome: number;
  totalExpenses: number;
}

export interface FinanceCategoryAmount {
  categoryId: string | null;
  name: string;
  nameAm: string | null;
  group: FinanceGroup;
  amount: number;
  previousAmount: number;
}

export interface FinancePoint {
  date: string;
  income: number;
  expenses: number;
  profit: number;
}

export interface FinanceReport {
  from: string;
  to: string;
  previousFrom: string;
  previousTo: string;
  allBranches: boolean;
  stockCostMethod: StockCostMethod | 'MIXED';
  stockPurchased: number;
  stockUsed: number;
  statement: ProfitStatement;
  previous: ProfitStatement;
  ratios: {
    grossMargin: number | null;
    netMargin: number | null;
    foodCost: number | null;
    labourCost: number | null;
    primeCost: number | null;
    breakEvenSales: number | null;
    breakEvenSalesPerDay: number | null;
  };
  expenses: FinanceCategoryAmount[];
  income: FinanceCategoryAmount[];
  monthly: boolean;
  points: FinancePoint[];
  cashFlow: {
    in: number;
    out: number;
    net: number;
    lines: { source: string; in: number; out: number }[];
    methods: { method: string; in: number; out: number }[];
  };
  position: {
    unpaidExpenses: number;
    overdueExpenses: number;
    incomeToCollect: number;
    tipsOwedToStaff: number;
    stockValue: number;
  };
}

/* Labels are English keys; pass them through the `t` pipe or translate(). */

export const FINANCE_GROUP_LABEL: Record<FinanceGroup, string> = {
  COSTOFGOODS: 'Cost of food and drinks',
  PAYROLL: 'Staff pay',
  OPERATING: 'Running costs',
  TAXANDFINANCE: 'Tax and finance',
  OTHERINCOME: 'Other income',
  CASHONLY: 'Cash only (not profit)',
};

export const FINANCE_METHOD_LABEL: Record<string, string> = {
  CASH: 'Cash',
  BANK: 'Bank transfer',
  TELEBIRR: 'Telebirr',
  CBE: 'CBE',
  ARIFPAY: 'ArifPay',
  OTHER: 'Other',
  UNSPECIFIED: 'Not specified',
};

export const FINANCE_METHODS: FinanceMethod[] = ['CASH', 'BANK', 'TELEBIRR', 'CBE', 'OTHER'];

export const FINANCE_FREQUENCY_LABEL: Record<FinanceFrequency, string> = {
  WEEKLY: 'Every week',
  MONTHLY: 'Every month',
  QUARTERLY: 'Every 3 months',
  YEARLY: 'Every year',
};

export const FINANCE_FREQUENCIES: FinanceFrequency[] = ['WEEKLY', 'MONTHLY', 'QUARTERLY', 'YEARLY'];

export const FINANCE_STATUS_LABEL: Record<FinanceStatus, string> = {
  PAID: 'Paid',
  UNPAID: 'Unpaid',
  OVERDUE: 'Overdue',
  VOIDED: 'Voided',
  NOTRECORDED: 'Not recorded',
};

export const FINANCE_STATUS_PILL: Record<FinanceStatus, string> = {
  PAID: 'pill-green',
  UNPAID: 'pill-amber',
  OVERDUE: 'pill-red',
  VOIDED: 'pill-grey',
  NOTRECORDED: 'pill-grey',
};

export const FINANCE_CASH_SOURCE_LABEL: Record<string, string> = {
  SALES: 'Customer payments',
  REFUNDS: 'Refunds to customers',
  TIPSRECEIVED: 'Tips received for staff',
  TIPSPAID: 'Tips paid to staff',
  OTHERINCOME: 'Other money in',
  STOCKPURCHASES: 'Stock purchases',
  EXPENSES: 'Expenses paid',
};

/** Tabs the signed-in person may open, in menu order. */
export function financeTabs(can: (permission: string) => boolean): { label: string; path: string; icon: IconName }[] {
  const tabs: { label: string; path: string; icon: IconName; permission: string }[] = [
    { label: 'Expenses & income', path: '/finance/entries', icon: 'wallet', permission: FinancePermissions.view },
    { label: 'Recurring bills', path: '/finance/recurring', icon: 'retract', permission: FinancePermissions.view },
    { label: 'Payroll', path: '/finance/payroll', icon: 'users', permission: FinancePermissions.payroll },
    { label: 'Finance setup', path: '/finance/setup', icon: 'settings', permission: FinancePermissions.configure },
  ];
  return tabs.filter((tab) => can(tab.permission)).map(({ label, path, icon }) => ({ label, path, icon }));
}

/** Sends people without the page's permission to the first finance page they may open. */
export const financeGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  if (auth.can(route.data['permission'] as string)) return true;
  return inject(Router).createUrlTree([firstFinancePath(auth)]);
};

export const financeHome: RedirectFunction = () => firstFinancePath(inject(AuthService));

/** The profit report now lives in the Reports page, so old links land on its tab. */
export const profitReportRedirect: RedirectFunction = () =>
  inject(Router).createUrlTree(['/manager/reports'], { queryParams: { tab: 'profit' } });

function firstFinancePath(auth: AuthService): string {
  return financeTabs((permission) => auth.can(permission))[0]?.path ?? auth.home();
}

/** Name in the current language; categories without an Amharic name keep the English one. */
export function financeCategoryName(name: string, nameAm: string | null | undefined, lang: 'en' | 'am'): string {
  return lang === 'am' && nameAm ? nameAm : name;
}

export function financeDay(key: string | null | undefined): string {
  if (!key) return '—';
  return dateFromKey(key).toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric' });
}

export function financeMonth(key: string): string {
  return dateFromKey(key).toLocaleDateString(locale(), { month: 'long', year: 'numeric' });
}

/** Trimmed text, or null so the API stores an empty field as empty. */
export function textOrNull(value: string | null | undefined): string | null {
  return value?.trim() || null;
}

export function positiveAmount(value: number | null): string | null {
  return Number(value) > 0 ? null : translate('Enter an amount greater than zero.');
}

@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly i18n = inject(I18nService);

  /** Pages reload when this changes, because entries, bills and staff belong to one branch. */
  readonly branchId = this.auth.branchId;

  can(permission: string): boolean {
    return this.auth.can(permission);
  }

  message(error: unknown): string {
    return this.api.message(error);
  }

  name(row: { name: string; nameAm: string | null }): string {
    return financeCategoryName(row.name, row.nameAm, this.i18n.lang());
  }

  categories(includeInactive = false): Promise<FinanceCategory[]> {
    return this.api.get('/finance/categories', { includeInactive });
  }

  saveCategory(input: FinanceCategoryInput, id?: string): Promise<FinanceCategory> {
    return id ? this.api.patch(`/finance/categories/${id}`, input) : this.api.post('/finance/categories', input);
  }

  entries(filter: FinanceEntryFilter, page: number): Promise<PagedEnvelope<FinanceEntry>> {
    return this.api.getPaged('/finance/entries', { ...filter, page, pageSize: FINANCE_PAGE_SIZE });
  }

  totals(filter: FinanceEntryFilter): Promise<FinanceEntryTotals> {
    return this.api.get('/finance/entries/totals', { ...filter });
  }

  saveEntry(input: FinanceEntryInput, id?: string): Promise<FinanceEntry> {
    return id ? this.api.patch(`/finance/entries/${id}`, input) : this.api.post('/finance/entries', input);
  }

  settleEntry(id: string, paidOn: string, paymentMethod: FinanceMethod): Promise<FinanceEntry> {
    return this.api.post(`/finance/entries/${id}/settle`, { paidOn, paymentMethod });
  }

  voidEntry(id: string, reason: string): Promise<FinanceEntry> {
    return this.api.post(`/finance/entries/${id}/void`, { reason });
  }

  recurring(): Promise<RecurringBill[]> {
    return this.api.get('/finance/recurring');
  }

  saveRecurring(input: RecurringBillInput & BranchTarget, id?: string): Promise<RecurringBill> {
    return id ? this.api.patch(`/finance/recurring/${id}`, input) : this.api.post('/finance/recurring', input);
  }

  recordRecurring(
    id: string,
    input: {
      dueDate: string;
      amount: number;
      isPaid: boolean;
      paidOn: string | null;
      paymentMethod: FinanceMethod | null;
      documentNumber: string | null;
    },
  ): Promise<FinanceEntry> {
    return this.api.post(`/finance/recurring/${id}/record`, input);
  }

  skipRecurring(id: string, dueDate: string): Promise<RecurringBill> {
    return this.api.post(`/finance/recurring/${id}/skip`, { dueDate });
  }

  employees(): Promise<FinanceEmployee[]> {
    return this.api.get('/finance/employees');
  }

  saveEmployee(input: FinanceEmployeeInput, id?: string): Promise<FinanceEmployee> {
    return id ? this.api.patch(`/finance/employees/${id}`, input) : this.api.post('/finance/employees', input);
  }

  importEmployees(): Promise<number> {
    return this.api.post('/finance/employees/import');
  }

  payroll(period: string): Promise<PayrollMonth> {
    return this.api.get('/finance/payroll', { period });
  }

  runPayroll(input: RunPayrollInput): Promise<PayrollMonth> {
    return this.api.post('/finance/payroll', input);
  }

  report(from: string, to: string, allBranches: boolean): Promise<FinanceReport> {
    return this.api.get('/finance/report', { from, to, allBranches });
  }

  settings(): Promise<FinanceSettings> {
    return this.api.get('/finance/settings');
  }

  saveSettings(input: FinanceSettings & BranchTarget): Promise<FinanceSettings> {
    return this.api.put('/finance/settings', input);
  }
}
