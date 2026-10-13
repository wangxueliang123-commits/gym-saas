<script lang="ts">
export default {
  onLaunch() {}
};
</script>

<style>
page {
  background: #f4f6f5;
  color: #1c2420;
  font-size: 28rpx;
}
.page {
  padding: 24rpx 24rpx 48rpx;
}
.card {
  background: #fff;
  border-radius: 16rpx;
  padding: 24rpx;
  margin-bottom: 20rpx;
}
.title {
  font-size: 34rpx;
  font-weight: 600;
  margin-bottom: 12rpx;
}
.muted {
  color: #66706b;
  font-size: 24rpx;
}
.row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 16rpx;
  margin-top: 12rpx;
}
input, .field {
  background: #f4f6f5;
  border-radius: 12rpx;
  padding: 16rpx 20rpx;
  margin-top: 12rpx;
}
button {
  margin-top: 16rpx;
  background: #1f6f4a;
  color: #fff;
  border-radius: 12rpx;
  font-size: 28rpx;
}
button.ghost {
  background: #e7f2ec;
  color: #1f6f4a;
}
.nav {
  display: flex;
  flex-wrap: wrap;
  gap: 12rpx;
}
.nav navigator {
  background: #e7f2ec;
  color: #1f6f4a;
  border-radius: 999rpx;
  padding: 10rpx 20rpx;
  font-size: 24rpx;
}
</style>
