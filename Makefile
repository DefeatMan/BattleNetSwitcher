DOTNET ?= dotnet
CONFIG ?= Release
RID    ?= win-x64

BUILD_DIR   := build
PUBLISH_DIR := $(BUILD_DIR)/publish
GUI_PROJ    := BattleNetSwitcher/BattleNetSwitcher.csproj
CLI_PROJ    := BattleNetSwitcher.Cli/BattleNetSwitcher.Cli.csproj
FLAGS       := -c $(CONFIG) -r $(RID)
SINGLE_FILE := --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true

.DEFAULT_GOAL := all
.PHONY: all gui cli publish clean help publish-package-fxdep \
        publish-gui-sc publish-cli-sc publish-gui-fxdep publish-cli-fxdep

gui publish-gui-sc publish-gui-fxdep: PROJECT := $(GUI_PROJ)
cli publish-cli-sc publish-cli-fxdep: PROJECT := $(CLI_PROJ)

all: gui cli

gui cli:
	$(DOTNET) build "$(PROJECT)" $(FLAGS) -o "$(BUILD_DIR)/$@"

publish: publish-gui-sc publish-cli-sc publish-gui-fxdep publish-cli-fxdep

publish-gui-sc publish-cli-sc:
	$(DOTNET) publish "$(PROJECT)" $(FLAGS) $(SINGLE_FILE) -o "$(PUBLISH_DIR)/$(@:publish-%=%)"

publish-gui-fxdep publish-cli-fxdep:
	$(DOTNET) publish "$(PROJECT)" $(FLAGS) --self-contained false -o "$(PUBLISH_DIR)/$(@:publish-%=%)"

publish-package-fxdep: publish-gui-fxdep publish-cli-fxdep
	cd "$(PUBLISH_DIR)" && zip -r BattleNetSwitcher-fxdep.zip gui-fxdep cli-fxdep

clean:
	-$(DOTNET) clean "$(GUI_PROJ)" $(FLAGS)
	-$(DOTNET) clean "$(CLI_PROJ)" $(FLAGS)
	-rm -rf "$(BUILD_DIR)"

help:
	@echo "make [all]                  构建 GUI 和 CLI，可单独运行 make gui 或 make cli"
	@echo "make publish                生成全部四种 Windows 产物"
	@echo "make publish-{gui,cli}-sc   自包含单文件"
	@echo "make publish-{gui,cli}-fxdep 依赖运行时版"
	@echo "make publish-package-fxdep  将两个依赖运行时版打成 ZIP"
	@echo "make clean                  清理构建产物"
	@echo "当前设置  CONFIG=$(CONFIG)  RID=$(RID)  DOTNET=$(DOTNET)"
