import { createContext, useContext, useEffect, useState } from 'react';
import toast from "react-hot-toast";
import { SESSION_EXPIRED_EVENT } from '../services/authService';
import { getStoredUser, setStoredUser, removeStoredUser } from '../utils/storage';
import { useMessageBlocking } from '../components/Messages/hooks/useMessageBlocking';

const ChatContext = createContext();

export function ChatProvider({ children }) {
  const [userInChat, setInChat] = useState(null);
  const [activeView, setActiveView] = useState("chats");
  const showUsers = activeView !== "chats";
  const [user, setUser] = useState(getStoredUser());
  const [refetchChats, setRefetchChats] = useState(false);
  const [showChatPartnerOperations, setShowChatPartnerOperations] = useState(false);
  const [updatedPartnerOperations, setUpdatedPartnerOperations] = useState("");
  const [usersToShow, setUsersToShow] = useState([]);

  const {
    preventedUsers,
    handlePreventSendMessage,
    checkIfUserPrevented,
    removePreventedUser
  } = useMessageBlocking();

  const resetChatState = () => {
    setInChat(null);
    setActiveView("chats");
    setUsersToShow([]);
    setShowChatPartnerOperations(false);
    setUpdatedPartnerOperations("");
    setRefetchChats(false);
  };

  const login = (userInfo) => {
    resetChatState();
    setStoredUser(userInfo);
    setUser(userInfo);
  };

  const logout = () => {
    resetChatState();
    removeStoredUser();
    setUser(null);
  };

  const closeChat = () => setInChat(null);

  useEffect(() => {
    const handleSessionExpired = () => {
      if (!getStoredUser()) return; // nobody is logged in, nothing to end
      logout();
      toast.error("Your session has expired. Please log in again.");
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, handleSessionExpired);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, handleSessionExpired);
  }, []);

  function setUserInChat(value) {
    if (value.chatPartnerId && value.chatPartnerName && value.chatPartnerImage) {
      const mappedChatInfo = {
        userId: value.chatPartnerId,
        receiverName: value.chatPartnerName,
        receiverImage: value.chatPartnerImage,
        lastMessageStatus: value.lastMessageStatus,
        bio: value.bio
      };
      setInChat({ type: mappedChatInfo, from: "previous chat partner" });
    } 
    else if (value.userId && value.username && value.profilePictureUrl && value.status) {
      const mappedChatInfo = {
        userId: value.userId,
        receiverImage: value.profilePictureUrl,
        receiverName: value.username,
        lastMessageStatus: value.status,
        bio: value.bio
      };
      setInChat({ type: mappedChatInfo, from: "new chat partner" });
    }
    else if (value.userId && value.username && value.profilePictureUrl) {
      const mappedChatInfo = {
        userId: value.userId,
        receiverImage: value.profilePictureUrl,
        receiverName: value.username,
        lastMessageStatus: "Read",
        bio: ""
      };
      setInChat({ type: mappedChatInfo, from: "group" });
    } 
    else if (value.groupId && value.username && value.userId&& value.userImg) {
      const mappedChatInfo = {
        userId: value.userId,
        receiverImage: value.userImg,
        receiverName: value.username,
        lastMessageStatus: "Read",
        bio: value.bio
      };
      setInChat({ type: mappedChatInfo, from: "group member" });
    }else {
      setInChat(null);
    }
  }

  return (
    <ChatContext.Provider value={{
      user,
      login,
      logout,
      showUsers,
      activeView,
      setActiveView,
      userInChat,
      setUserInChat,
      closeChat,
      refetchChats,
      setRefetchChats,
      usersToShow,
      setUsersToShow,
      showChatPartnerOperations,
      setShowChatPartnerOperations,
      updatedPartnerOperations,
      setUpdatedPartnerOperations,
      preventedUsers,
      handlePreventSendMessage,
      checkIfUserPrevented,
      removePreventedUser
    }}>
      {children}
    </ChatContext.Provider>
  );
}

export function useChat() {
  const context = useContext(ChatContext);
  if (!context) {
    throw new Error('useChat must be used within a ChatProvider');
  }
  return context;
}
