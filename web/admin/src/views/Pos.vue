<script setup lang="ts">
import { onMounted, reactive, ref, watch } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";
import { api } from "../api";

type Product = { id: string; name: string; price: number; stock: number };
type MemberCoupon = { id: string; name: string; type: string; value: number; threshold: number; status: string };

const channels: Record<string, string> = { wechat: "微信", alipay: "支付宝", cash: "现金", pos: "POS", balance: "储值余额" };
const router = useRouter();
const products = ref<Product[]>([]);
const coupons = ref<MemberCoupon[]>([]);
const form = reactive({ memberId: "", productId: "", itemType: "retail", qty: 1, price: 0, memberCouponId: "" });
const lines = ref([{ channel: "cash", amount: 0 }, { channel: "wechat", amount: 0 }]);

watch(
  () => form.productId,
  (productId) => {
    const product = products.value.find((item) => item.id === productId);
    if (product) {
      form.itemType = "product";
      form.price = product.price;
      return;
    }
    form.itemType = "retail";
  }
);

function couponLabel(item: MemberCoupon) {
  const benefit = item.type === "discount" ? `减${item.value}%` : `减${item.value}元`;
  return `${item.name} · 满${item.threshold}${benefit}`;
}

async function loadCoupons() {
  coupons.value = [];
  form.memberCouponId = "";
  if (!form.memberId) return;
  try {
    coupons.value = await api<MemberCoupon[]>(`/admin/member-coupons?memberId=${form.memberId}&status=unused`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "优惠券加载失败");
  }
}

async function checkout() {
  try {
    const result = await api<{ orderId: string; status: string }>("/admin/pos/checkout", {
      method: "POST",
      idempotent: true,
      body: {
        memberId: form.memberId || null,
        memberCouponId: form.memberCouponId || null,
        items: [{ itemType: form.itemType, itemId: form.productId || null, qty: form.qty, price: form.price }],
        payments: lines.value.filter((line) => line.amount > 0)
      }
    });
    ElMessage.success(result.status === "paid" ? "已收齐" : "已入账，订单仍待支付");
    router.push(`/orders/${result.orderId}`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "收银失败");
  }
}

onMounted(async () => {
  products.value = await api<Product[]>("/admin/products");
});
</script>

<template>
  <el-card>
    <template #header>前台收银</template>
    <el-form label-width="90px" style="max-width: 520px">
      <el-form-item label="会员 ID">
        <div class="pay-line">
          <el-input v-model="form.memberId" placeholder="余额支付或用券时必填" @change="loadCoupons" />
          <el-button @click="loadCoupons">查询优惠券</el-button>
        </div>
      </el-form-item>
      <el-form-item label="优惠券">
        <el-select v-model="form.memberCouponId" clearable placeholder="不使用" style="width: 100%">
          <el-option v-for="item in coupons" :key="item.id" :label="couponLabel(item)" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="商品">
        <el-select v-model="form.productId" clearable placeholder="不选则按自定义项目收款" style="width: 100%">
          <el-option v-for="item in products" :key="item.id" :label="`${item.name} · ${item.price}元 · 库存${item.stock}`" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item v-if="!form.productId" label="项目"><el-input v-model="form.itemType" /></el-form-item>
      <el-form-item label="数量"><el-input-number v-model="form.qty" :min="1" /></el-form-item>
      <el-form-item label="单价"><el-input-number v-model="form.price" :min="0" :disabled="!!form.productId" /></el-form-item>
      <el-form-item label="组合支付">
        <div>
          <div v-for="(line, index) in lines" :key="index" class="pay-line">
            <el-select v-model="line.channel" style="width: 140px">
              <el-option v-for="(label, value) in channels" :key="value" :label="label" :value="value" />
            </el-select>
            <el-input-number v-model="line.amount" :min="0" />
          </div>
        </div>
      </el-form-item>
      <el-button type="primary" @click="checkout">收款</el-button>
    </el-form>
  </el-card>
</template>

<style scoped>
.pay-line { display: flex; gap: 8px; margin-bottom: 8px; }
</style>
