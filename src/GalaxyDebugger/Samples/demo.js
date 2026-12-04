// ---------------------------------------------------------------------------
// demo.js — 面向 LLM Agent 的 WinForms 界面测试脚本示例
//
// 宿主注入的全局对象：
//   test    测试门面 DSL（click / type / select / check / expect / screenshot ...）
//   ui      底层控件操作层（高级用法，一般不需要）
//   assert  等价于 test.require，失败即中断脚本
//   step    等价于 test.step
//   log     等价于 test.log（console.log 也可以）
//   shot    等价于 test.shot
//
// 运行方式见 GalaxyDebugger/README.md
// ---------------------------------------------------------------------------

test.step('1. 初始状态检查');

test.expect(test.exists('txtName'), '姓名输入框应该存在');
test.expect(test.exists('btnSubmit'), '提交按钮应该存在');
test.expectText('lblResult', '');
test.expectText('lblFooter', '提交次数：0');
test.screenshot('panel1', 'step1_initial.png');

test.step('2. 填写表单');

test.type('张三', 'txtName');
test.select('cboType', 1);              // 0=标准 1=加急 2=内部
test.check('chkUrgent');

test.expect(test.text('txtName') === '张三', '姓名输入框的内容应该是“张三”');
test.expect(test.checked('chkUrgent'), '加急复选框应该被勾选');
test.screenshot('panel1', 'step2_form_filled.png');

test.step('3. 提交并断言结果');

test.click('btnSubmit');

test.expectText('lblResult', '提交成功：张三 / 加急');
test.expectText('lblFooter', '提交次数：1');
test.expect(test.text('lblSummary').indexOf('张三') >= 0, '摘要里应该出现姓名');
test.screenshot();                       // 整窗截图，让视觉 LLM 看到完整界面

test.step('4. 切换到“详细”选项卡');

test.selectText('tabInfo', '详细');
test.expect(test.visible('lblDetail'), '切到“详细”页后说明文本应该可见');
test.screenshot('tabInfo', 'step4_detail_tab.png');

test.step('5. 重置');

test.click('btnReset');

test.expectText('txtName', '');
test.expectText('lblResult', '');
test.expectText('lblFooter', '提交次数：0');
test.expect(!test.checked('chkUrgent'), '重置后加急复选框应该取消勾选');
test.screenshot('panel1');

test.step('6. 错误路径');

test.click('btnSubmit');                 // 姓名为空，应该给出错误提示
test.expectText('lblResult', '错误：请填写姓名');
test.screenshot();                       // 失败界面的截图同样会进入报告

// 全局简写：失败会中断脚本并把原因写进报告
assert(test.exists('btnReset'), '重置按钮必须存在');

log('demo.js 执行完毕：共产生 ' + '6 组步骤');
