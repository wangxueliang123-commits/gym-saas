<script setup lang="ts">
import { computed, nextTick, onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing, loadSession } from "../api";

type DeskCard = {
  id: string;
  cardNo: string;
  name: string;
  kind: string;
  remainTimes: number | null;
  balance: number;
  endAt: string | null;
  status: string;
  expired: boolean;
  onLeave: boolean;
};
type DeskMember = {
  id: string;
  name: string;
  phone: string;
  status: string;
  avatarUrl: string | null;
  matchedCardId: string | null;
  warnings: string[];
  cards: DeskCard[];
};
type Product = { id: string; name: string; price: number; stock: number };
type Coupon = { id: string; name: string; type: string; value: number; threshold: number };
type Receipt = {
  orderId: string;
  orderNo: string;
  orderType: string;
  memberName: string | null;
  remark: string | null;
  totalAmount: number;
  discountAmount: number;
  paidAmount: number;
  recognized: number;
  status: string;
  createdAt: string;
  storeName: string;
  lines: { name: string; qty: number; price: number; amount: number }[];
  payments: { channel: string; amount: number }[];
};
type LogRow = {
  orderId: string;
  orderNo: string;
  orderType: string;
  memberName: string | null;
  summary: string;
  amount: number;
  status: string;
  createdAt: string;
  canVoid: boolean;
};

const kinds: Record<string, string> = { times: "次卡", period: "期限卡", stored_value: "储值卡", pt: "私教课包" };
const statuses: Record<string, string> = {
  active: "正常",
  inactive: "未启用",
  frozen: "请假",
  expired: "已过期",
  depleted: "已用完",
  refunded: "已退",
  blacklist: "黑名单",
  disabled: "停用",
  paid: "已完成",
  pending: "待支付"
};
const orderTypes: Record<string, string> = { consume_times: "扣次", consume_balance: "扣钱", retail: "商品" };
const channels: Record<string, string> = { cash: "现金", wechat: "微信", alipay: "支付宝", pos: "POS", balance: "储值余额" };

const scanRef = ref<{ focus: () => void } | null>(null);
const query = ref("");
const member = ref<DeskMember | null>(null);
const cardId = ref("");
const times = reactive({ count: 1, item: "", remark: "" });
const balance = reactive({ amount: 0, remark: "" });
const products = ref<Product[]>([]);
const coupons = ref<Coupon[]>([]);
const couponId = ref("");
const saleRemark = ref("");
const cart = ref<{ productId: string; name: string; price: number; qty: number }[]>([]);
const productId = ref("");
const payments = ref([{ channel: "cash", amount: 0 }]);
const logs = ref<LogRow[]>([]);
const receipt = ref<Receipt | null>(null);
const receiptShown = computed({
  get: () => receipt.value !== null,
  set: (open: boolean) => {
    if (!open) receipt.value = null;
  }
});
const storeName = loadSession()?.user.stores[0]?.name || "门店";

const selected = computed(() => member.value?.cards.find((item) => item.id === cardId.value) ?? null);
const cartTotal = computed(() => cart.value.reduce((sum, line) => sum + line.price * line.qty, 0));
const discount = computed(() => {
  const coupon = coupons.value.find((item) => item.id === couponId.value);
  if (!coupon || cartTotal.value < coupon.threshold) return 0;
  const raw = coupon.type === "discount" ? (cartTotal.value * coupon.value) / 100 : coupon.value;
  return Math.min(cartTotal.value, Math.round(raw * 100) / 100);
});
const payable = computed(() => Math.round((cartTotal.value - discount.value) * 100) / 100);

function selectCard(row: DeskCard) {
  cardId.value = row.id;
}

function focusScan() {
  nextTick(() => scanRef.value?.focus());
}

async function lookup() {
  const q = query.value.trim();
  if (!q) return;
  try {
    member.value = await api<DeskMember>(`/admin/desk/lookup?q=${encodeURIComponent(q)}`);
    cardId.value = member.value.matchedCardId || member.value.cards.find((item) => item.kind === "times")?.id || member.value.cards[0]?.id || "";
    couponId.value = "";
    await loadCoupons();
    query.value = "";
  } catch (error) {
    member.value = null;
    ElMessage.error(error instanceof Error ? error.message : "没有找到会员");
  } finally {
    focusScan();
  }
}

function walkIn() {
  member.value = null;
  cardId.value = "";
  coupons.value = [];
  couponId.value = "";
  focusScan();
}

async function loadCoupons() {
  coupons.value = [];
  if (!member.value) return;
  try {
    coupons.value = await api<Coupon[]>(`/admin/member-coupons?memberId=${member.value.id}&status=unused`);
  } catch {
    coupons.value = [];
  }
}

async function loadToday() {
  if (!can("order:view")) return;
  logs.value = await api<LogRow[]>("/admin/desk/today");
}

async function deductTimes() {
  if (!selected.value) return;
  try {
    receipt.value = await api<Receipt>("/admin/desk/times", {
      method: "POST",
      idempotent: true,
      body: { memberCardId: selected.value.id, count: times.count, item: times.item || null, remark: times.remark || null }
    });
    ElMessage.success("已扣次");
    times.item = "";
    times.remark = "";
    times.count = 1;
    await refreshMember();
    await loadToday();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "扣次失败");
  }
}

async function deductBalance() {
  if (!selected.value) return;
  try {
    receipt.value = await api<Receipt>("/admin/desk/balance", {
      method: "POST",
      idempotent: true,
      body: { memberCardId: selected.value.id, amount: balance.amount, remark: balance.remark || null }
    });
    ElMessage.success("已扣款");
    balance.amount = 0;
    balance.remark = "";
    await refreshMember();
    await loadToday();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "扣款失败");
  }
}

function addProduct() {
  const product = products.value.find((item) => item.id === productId.value);
  if (!product) return;
  const line = cart.value.find((item) => item.productId === product.id);
  if (line) line.qty += 1;
  else cart.value.push({ productId: product.id, name: product.name, price: product.price, qty: 1 });
}

function fillCash() {
  payments.value = [{ channel: "cash", amount: payable.value }];
}

async function sell() {
  if (cart.value.length === 0) {
    ElMessage.error("请先加入商品");
    return;
  }
  const paying = payments.value.filter((line) => line.amount > 0);
  try {
    const result = await api<{ orderId: string }>("/admin/pos/checkout", {
      method: "POST",
      idempotent: true,
      body: {
        memberId: member.value?.id ?? null,
        memberCouponId: couponId.value || null,
        remark: saleRemark.value || null,
        items: cart.value.map((line) => ({ itemType: "product", itemId: line.productId, qty: line.qty, price: line.price })),
        payments: paying
      }
    });
    receipt.value = await api<Receipt>(`/admin/desk/orders/${result.orderId}/receipt`);
    ElMessage.success("收款完成");
    cart.value = [];
    saleRemark.value = "";
    couponId.value = "";
    payments.value = [{ channel: "cash", amount: 0 }];
    products.value = await api<Product[]>("/admin/products");
    await refreshMember();
    await loadToday();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "收款失败");
  }
}

async function refreshMember() {
  if (!member.value) return;
  const current = member.value.cards.find((item) => item.id === cardId.value)?.cardNo || member.value.phone;
  query.value = current;
  await lookup();
}

async function voidOrder(row: LogRow) {
  try {
    receipt.value = await api<Receipt>(`/admin/desk/orders/${row.orderId}/void`, {
      method: "POST",
      idempotent: true,
      body: { reason: "前台撤销" }
    });
    ElMessage.success("已撤销");
    await refreshMember();
    await loadToday();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "撤销失败");
  }
}

async function openReceipt(row: LogRow) {
  receipt.value = await api<Receipt>(`/admin/desk/orders/${row.orderId}/receipt`);
}

function printReceipt() {
  window.print();
}

onMounted(async () => {
  focusScan();
  if (can("product:view")) products.value = await api<Product[]>("/admin/products");
  await loadToday();
});
</script>

<template>
  <div>
    <el-card class="desk-screen">
      <template #header>
        <div class="title-row">
          <strong>前台消费</strong>
          <span class="hint">刷会员卡、扫会员码或输入手机号后回车</span>
        </div>
      </template>
      <div class="scan-row">
        <el-input ref="scanRef" v-model="query" size="large" placeholder="卡号 / 手机号 / 会员码" @keyup.enter="lookup" />
        <el-button size="large" type="primary" @click="lookup">查找</el-button>
        <el-button size="large" @click="walkIn">散客购买</el-button>
      </div>

      <div v-if="member" class="member-grid">
        <div class="profile">
          <img v-if="member.avatarUrl" class="photo" :src="member.avatarUrl" alt="" />
          <div v-else class="photo placeholder">{{ member.name.slice(0, 1) }}</div>
          <div>
            <div class="name">{{ member.name }}</div>
            <div class="muted">{{ member.phone }} · {{ statuses[member.status] || member.status }}</div>
            <div class="tags">
              <el-tag v-for="item in member.warnings" :key="item" type="danger">{{ item }}</el-tag>
            </div>
          </div>
        </div>
        <el-table :data="member.cards" size="small" highlight-current-row @row-click="selectCard">
          <el-table-column width="48">
            <template #default="{ row }">
              <el-radio v-model="cardId" class="only-dot" :label="row.id" />
            </template>
          </el-table-column>
          <el-table-column prop="name" label="卡" />
          <el-table-column label="类型" width="90">
            <template #default="{ row }">{{ kinds[row.kind] || row.kind }}</template>
          </el-table-column>
          <el-table-column prop="cardNo" label="卡号" />
          <el-table-column label="剩余次数" width="90">
            <template #default="{ row }">{{ row.remainTimes ?? "—" }}</template>
          </el-table-column>
          <el-table-column label="余额" width="90">
            <template #default="{ row }">{{ row.balance }}</template>
          </el-table-column>
          <el-table-column label="到期" width="170">
            <template #default="{ row }">{{ formatBeijing(row.endAt) || "—" }}</template>
          </el-table-column>
          <el-table-column label="状态" width="90">
            <template #default="{ row }">
              <el-tag v-if="row.onLeave" type="warning">请假</el-tag>
              <el-tag v-else-if="row.expired" type="danger">已过期</el-tag>
              <span v-else>{{ statuses[row.status] || row.status }}</span>
            </template>
          </el-table-column>
        </el-table>
      </div>
      <el-empty v-else description="未选择会员，可以直接卖商品给散客" />

      <div class="actions">
        <el-card v-if="can('card:edit')" shadow="never">
          <template #header>扣次</template>
          <el-form label-width="72px">
            <el-form-item label="次数"><el-input-number v-model="times.count" :min="1" :max="99" /></el-form-item>
            <el-form-item label="项目"><el-input v-model="times.item" placeholder="可选，如私教体验" /></el-form-item>
            <el-form-item label="备注"><el-input v-model="times.remark" /></el-form-item>
            <el-button type="primary" :disabled="selected?.kind !== 'times'" @click="deductTimes">确认扣次</el-button>
          </el-form>
        </el-card>
        <el-card v-if="can('card:edit')" shadow="never">
          <template #header>扣钱</template>
          <el-form label-width="72px">
            <el-form-item label="金额"><el-input-number v-model="balance.amount" :min="0" :precision="2" /></el-form-item>
            <el-form-item label="备注"><el-input v-model="balance.remark" /></el-form-item>
            <el-button type="primary" :disabled="selected?.kind !== 'stored_value'" @click="deductBalance">确认扣款</el-button>
          </el-form>
        </el-card>
        <el-card v-if="can('order:pay')" shadow="never" class="sale">
          <template #header>购买商品</template>
          <div class="scan-row">
            <el-select v-model="productId" filterable placeholder="选择商品" style="flex: 1">
              <el-option v-for="item in products" :key="item.id" :label="`${item.name} · ${item.price}元 · 库存${item.stock}`" :value="item.id" />
            </el-select>
            <el-button @click="addProduct">加入</el-button>
          </div>
          <el-table :data="cart" size="small" empty-text="购物车是空的">
            <el-table-column prop="name" label="商品" />
            <el-table-column prop="price" label="单价" width="80" />
            <el-table-column label="数量" width="130">
              <template #default="{ row }"><el-input-number v-model="row.qty" :min="1" size="small" /></template>
            </el-table-column>
            <el-table-column label="" width="70">
              <template #default="{ $index }"><el-button link type="danger" @click="cart.splice($index, 1)">移除</el-button></template>
            </el-table-column>
          </el-table>
          <el-form label-width="72px" class="sale-form">
            <el-form-item label="优惠券">
              <el-select v-model="couponId" clearable placeholder="不使用" :disabled="!member" style="width: 100%">
                <el-option v-for="item in coupons" :key="item.id" :label="`${item.name} · 满${item.threshold}`" :value="item.id" />
              </el-select>
            </el-form-item>
            <el-form-item label="备注"><el-input v-model="saleRemark" /></el-form-item>
            <el-form-item label="应付"><span>{{ payable }} 元</span><el-button link type="primary" @click="fillCash">填入现金</el-button></el-form-item>
            <el-form-item label="支付">
              <div>
                <div v-for="(line, index) in payments" :key="index" class="scan-row">
                  <el-select v-model="line.channel" style="width: 120px">
                    <el-option v-for="(label, value) in channels" :key="value" :label="label" :value="value" :disabled="value === 'balance' && !member" />
                  </el-select>
                  <el-input-number v-model="line.amount" :min="0" :precision="2" />
                </div>
                <el-button link @click="payments.push({ channel: 'wechat', amount: 0 })">加一种支付</el-button>
              </div>
            </el-form-item>
            <el-button type="primary" @click="sell">收款</el-button>
          </el-form>
        </el-card>
      </div>

      <h3>今日消费</h3>
      <el-table :data="logs" size="small" empty-text="今天还没有消费">
        <el-table-column label="时间" width="170">
          <template #default="{ row }">{{ formatBeijing(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column prop="memberName" label="会员" width="100" />
        <el-table-column label="类型" width="80">
          <template #default="{ row }">{{ orderTypes[row.orderType] || row.orderType }}</template>
        </el-table-column>
        <el-table-column prop="summary" label="内容" />
        <el-table-column prop="amount" label="金额" width="90" />
        <el-table-column label="状态" width="90">
          <template #default="{ row }">{{ row.status === "refunded" ? "已撤销" : statuses[row.status] || row.status }}</template>
        </el-table-column>
        <el-table-column label="" width="140">
          <template #default="{ row }">
            <el-button link @click="openReceipt(row)">小票</el-button>
            <el-button v-if="row.canVoid && can('order:refund')" link type="danger" @click="voidOrder(row)">撤销</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="receiptShown" title="消费小票" width="360px">
      <div v-if="receipt" class="ticket-preview">
        <div>{{ receipt.storeName }}</div>
        <div>{{ orderTypes[receipt.orderType] || "消费" }} · {{ receipt.orderNo }}</div>
        <div>{{ formatBeijing(receipt.createdAt) }}</div>
        <div>{{ receipt.memberName || "散客" }}</div>
        <div v-for="line in receipt.lines" :key="line.name" class="ticket-line">
          <span>{{ line.name }} × {{ line.qty }}</span>
          <span>{{ line.amount }}</span>
        </div>
        <div v-if="receipt.remark">备注 {{ receipt.remark }}</div>
        <div v-for="pay in receipt.payments" :key="pay.channel" class="ticket-line">
          <span>{{ channels[pay.channel] || pay.channel }}</span>
          <span>{{ pay.amount }}</span>
        </div>
        <div class="ticket-line"><span>应付</span><span>{{ Math.round((receipt.totalAmount - receipt.discountAmount) * 100) / 100 }}</span></div>
        <div v-if="receipt.recognized">确认收入 {{ receipt.recognized }}</div>
        <div>{{ receipt.status === "refunded" ? "已撤销" : "已入账" }}</div>
      </div>
      <template #footer>
        <el-button @click="receipt = null">关闭</el-button>
        <el-button type="primary" @click="printReceipt">打印</el-button>
      </template>
    </el-dialog>

    <div v-if="receipt" class="ticket">
      <div class="ticket-store">{{ receipt.storeName || storeName }}</div>
      <div>消费小票</div>
      <div>{{ receipt.orderNo }}</div>
      <div>{{ formatBeijing(receipt.createdAt) }}</div>
      <div>{{ receipt.memberName || "散客" }}</div>
      <div v-for="line in receipt.lines" :key="`${line.name}-${line.qty}`" class="ticket-line">
        <span>{{ line.name }} × {{ line.qty }}</span><span>{{ line.amount }}</span>
      </div>
      <div v-if="receipt.remark">备注 {{ receipt.remark }}</div>
      <div v-for="pay in receipt.payments" :key="`p-${pay.channel}`" class="ticket-line">
        <span>{{ channels[pay.channel] || pay.channel }}</span><span>{{ pay.amount }}</span>
      </div>
      <div v-if="receipt.recognized">确认收入 {{ receipt.recognized }}</div>
    </div>
  </div>
</template>

<style scoped>
.title-row, .scan-row, .profile, .ticket-line { display: flex; gap: 8px; align-items: center; }
.title-row { justify-content: space-between; }
.hint, .muted { color: #667; font-size: 13px; }
.scan-row { margin-bottom: 12px; }
.member-grid { display: grid; gap: 12px; margin: 12px 0; }
.profile { align-items: flex-start; }
.photo { width: 72px; height: 72px; border-radius: 8px; object-fit: cover; background: #e5e7eb; }
.placeholder { display: grid; place-items: center; font-size: 28px; color: #334; }
.name { font-size: 20px; font-weight: 700; }
.tags { display: flex; gap: 6px; margin-top: 6px; }
.actions { display: grid; grid-template-columns: 280px 280px 1fr; gap: 12px; margin: 16px 0; }
.sale-form { margin-top: 12px; }
.only-dot :deep(.el-radio__label) { display: none; padding: 0; }
.ticket { display: none; }
.ticket-preview { font-family: ui-monospace, monospace; line-height: 1.6; }
@media print {
  .desk-screen, .el-overlay { display: none !important; }
  .ticket { display: block; width: 280px; font-family: ui-monospace, monospace; }
  .ticket-line { justify-content: space-between; }
}
</style>
