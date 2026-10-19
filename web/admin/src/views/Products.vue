<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Product = { id: string; name: string; price: number; stock: number; lowStock: boolean };

const rows = ref<Product[]>([]);
const onlyLow = ref(false);
const createOpen = ref(false);
const stockOpen = ref(false);
const stockMode = ref<"in" | "out" | "check">("in");
const createForm = reactive({ name: "", price: 0 });
const stockForm = reactive({ productId: "", qty: 1 });
const modeText = { in: "入库", out: "出库", check: "盘点" };

async function load() {
  rows.value = await api<Product[]>(`/admin/products${onlyLow.value ? "?lowStock=true" : ""}`);
}

async function create() {
  try {
    await api("/admin/products", { method: "POST", body: { name: createForm.name, price: createForm.price } });
    createOpen.value = false;
    createForm.name = "";
    createForm.price = 0;
    ElMessage.success("商品已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

function openStock(mode: "in" | "out" | "check", row?: Product) {
  stockMode.value = mode;
  stockForm.productId = row?.id ?? "";
  stockForm.qty = mode === "check" ? row?.stock ?? 0 : 1;
  stockOpen.value = true;
}

async function submitStock() {
  try {
    await api(`/admin/stock/${stockMode.value}`, {
      method: "POST",
      body: { productId: stockForm.productId, qty: stockForm.qty }
    });
    stockOpen.value = false;
    ElMessage.success(`${modeText[stockMode.value]}已记账`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "库存操作失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-button v-if="can('product:edit')" type="primary" @click="createOpen = true">新建商品</el-button>
      <el-checkbox v-model="onlyLow" @change="load">只看低库存</el-checkbox>
    </div>
    <el-table :data="rows">
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="price" label="单价" />
      <el-table-column prop="stock" label="库存" />
      <el-table-column label="预警">
        <template #default="{ row }"><el-tag v-if="row.lowStock" type="danger">低库存</el-tag></template>
      </el-table-column>
      <el-table-column label="操作" width="180">
        <template #default="{ row }">
          <template v-if="can('product:edit')">
            <el-button link type="primary" @click="openStock('in', row)">入库</el-button>
            <el-button link type="primary" @click="openStock('out', row)">出库</el-button>
            <el-button link type="primary" @click="openStock('check', row)">盘点</el-button>
          </template>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="createOpen" title="新建商品" width="420px">
    <el-form label-width="80px">
      <el-form-item label="名称"><el-input v-model="createForm.name" /></el-form-item>
      <el-form-item label="单价"><el-input-number v-model="createForm.price" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="stockOpen" :title="modeText[stockMode]" width="420px">
    <el-form label-width="80px">
      <el-form-item label="商品">
        <el-select v-model="stockForm.productId" style="width: 100%">
          <el-option v-for="row in rows" :key="row.id" :label="row.name" :value="row.id" />
        </el-select>
      </el-form-item>
      <el-form-item :label="stockMode === 'check' ? '实盘数量' : '数量'">
        <el-input-number v-model="stockForm.qty" :min="0" />
      </el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="submitStock">确认</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; align-items: center; gap: 16px; margin-bottom: 12px; }
</style>
